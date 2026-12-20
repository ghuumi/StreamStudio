(function () {
  'use strict';

  var context;
  var editorBars = new WeakMap();
  var editorSounds = new Map();
  var editorNext = 0;
  var root = typeof window !== 'undefined' ? window : globalThis;
  if (root.StreamStudioSound) { return; }

  function audioContext() {
    if (!context) {
      var Audio = root.AudioContext || root.webkitAudioContext;
      if (Audio) { context = new Audio(); }
    }
    return context;
  }

  // Unlock from an actual click, including for later sounds played by hotkeys or the overlay.
  if (typeof document !== 'undefined' && document.addEventListener) {
    document.addEventListener('pointerdown', function () {
      var audio = audioContext();
      if (audio && audio.state === 'suspended') { var p = audio.resume(); if (p && p.catch) { p.catch(function () { }); } }
    }, true);
  }

  function number(value, fallback) {
    return typeof value === 'number' && Number.isFinite(value) ? value : fallback;
  }

  function bounds(trim) {
    trim = trim || {};
    var start = Math.max(0, number(trim.startSeconds, 0));
    var end = number(trim.endSeconds, null);
    return { start: start, end: end !== null && end > start ? end : null };
  }

  function play(url, volume, trim, onEnd, onError) {
    var audio = new Audio();
    // Boosted cross-origin media is silenced by Web Audio unless CORS is set before loading.
    audio.crossOrigin = 'anonymous';
    if (url !== undefined && url !== null) { audio.src = url; }
    var range = bounds(trim);
    var level = Math.min(2, Math.max(0, number(volume, 1)));
    var source, gain, limiter, timer, finished = false, ready = false;
    var handle = { audio: audio, stop: stop };

    function finish(ok, notify) {
      if (finished) { return; }
      finished = true;
      if (timer !== undefined) { clearInterval(timer); }
      try { audio.pause(); } catch (_) { }
      if (source) { try { source.disconnect(); } catch (_) { } }
      if (gain) { gain.disconnect(); }
      if (limiter) { limiter.disconnect(); }
      if (notify === false) { return; }
      if (ok) { if (onEnd) { onEnd(); } } else if (onError) { onError(); }
    }

    function stop(notify) { finish(false, notify !== true ? false : true); }

    function checkEnd() {
      if (!ready || range.end === null || finished) { return; }
      if (audio.currentTime >= range.end) { finish(true); }
    }

    function setStart() {
      if (ready || finished) { return; }
      ready = true;
      var length = Number.isFinite(audio.duration) ? audio.duration : Infinity;
      if (range.start >= length || range.end !== null && range.end <= range.start) { finish(true); return; }
      try { if (range.start > 0) { audio.currentTime = range.start; } } catch (_) { }
      if (range.end !== null && range.end < length) { timer = setInterval(checkEnd, 20); }
    }

    audio.preload = 'auto';
    audio.volume = level > 1 ? 1 : level;
    if (level > 1) {
      try {
        var ac = audioContext();
        if (ac) {
          source = ac.createMediaElementSource(audio);
          gain = ac.createGain();
          gain.gain.value = level;
          limiter = ac.createDynamicsCompressor();
          limiter.threshold.value = -1;
          limiter.knee.value = 0;
          limiter.ratio.value = 20;
          limiter.attack.value = 0.001;
          limiter.release.value = 0.1;
          source.connect(gain); gain.connect(limiter); limiter.connect(ac.destination);
          if (ac.state === 'suspended') { var resume = ac.resume(); if (resume && resume.catch) { resume.catch(function () { }); } }
        }
      } catch (_) {
        if (source) { try { source.disconnect(); } catch (_) { } }
        if (gain) { gain.disconnect(); }
        if (limiter) { limiter.disconnect(); }
        source = gain = limiter = null;
      }
    }
    function listen(name, callback) { if (audio.addEventListener) { audio.addEventListener(name, callback); } else { audio['on' + name] = callback; } }
    listen('loadedmetadata', setStart);
    listen('timeupdate', checkEnd);
    listen('ended', function () { finish(true); });
    listen('error', function () { finish(false); });
    if (audio.readyState >= 1) { setStart(); }
    else if (range.start > 0) { try { audio.currentTime = range.start; } catch (_) { } }
    if (finished) { return handle; }
    var promise = audio.play();
    if (promise && promise.catch) { promise.catch(function () { if (!finished) { finish(false); } }); }
    return handle;
  }

  function stop(handle) {
    if (handle) { handle.stop(); }
  }

  async function loadEditor(url, canvas) {
    var ac = audioContext();
    if (!ac) { throw new Error('Sound editing is not available in this browser.'); }
    var response = await fetch(url);
    if (!response.ok) { throw new Error('The sound file could not be opened.'); }
    var data = await response.arrayBuffer();
    var buffer = await ac.decodeAudioData(data);
    var duration = buffer.duration;
    if (!Number.isFinite(duration) || duration <= 0) { throw new Error('The sound has no playable audio.'); }
    var channels = [];
    for (var c = 0; c < buffer.numberOfChannels; c++) { channels.push(buffer.getChannelData(c)); }
    var bars = [];
    for (var i = 0; i < 96; i++) {
      var from = Math.floor(i * buffer.length / 96);
      var to = Math.max(from + 1, Math.floor((i + 1) * buffer.length / 96));
      var peak = 0;
      var step = Math.max(1, Math.floor((to - from) / 100));
      for (var j = from; j < to; j += step) {
        for (var k = 0; k < channels.length; k++) { peak = Math.max(peak, Math.abs(channels[k][j] || 0)); }
      }
      bars.push(peak);
    }
    editorBars.set(canvas, bars);
    drawEditor(canvas, duration, 0, duration);
    return duration;
  }

  function drawEditor(canvas, duration, start, end) {
    if (!canvas) { return; }
    var bars = editorBars.get(canvas);
    if (!bars) { return; }
    var width = canvas.width, height = canvas.height;
    var ctx = canvas.getContext('2d');
    ctx.clearRect(0, 0, width, height);
    var middle = height / 2;
    for (var i = 0; i < bars.length; i++) {
      var position = (i + 0.5) / bars.length * duration;
      ctx.fillStyle = position >= start && position <= end ? '#A78BFA' : '#59546D';
      var h = Math.max(2, bars[i] * (height - 8));
      ctx.fillRect(i * width / bars.length + 1, middle - h / 2, Math.max(1, width / bars.length - 3), h);
    }
  }

  function notifyEditor(id, target, method) {
    var current = editorSounds.get(id);
    if (!current || current.target !== target) { return; }
    editorSounds.delete(id);
    target.invokeMethodAsync(method).catch(function () { });
  }

  function previewEditor(id, url, volume, trim, target) {
    stopEditor(id);
    if (!target) { return; }
    var preview = { handle: null, target: target };
    editorSounds.set(id, preview);
    var handle;
    try {
      handle = play(url, volume, trim, function () { notifyEditor(id, target, 'EditorPreviewEnded'); },
        function () { notifyEditor(id, target, 'EditorPreviewFailed'); });
    } catch (error) {
      if (editorSounds.get(id) === preview) { editorSounds.delete(id); }
      throw error;
    }
    if (editorSounds.get(id) === preview) { preview.handle = handle; }
    else { stop(handle); }
  }

  function stopEditor(id) {
    var current = editorSounds.get(id);
    if (current) { editorSounds.delete(id); if (current.handle) { stop(current.handle); } }
  }

  function stopAllEditorSounds() {
    var current = Array.from(editorSounds.entries());
    current.forEach(function (entry) {
      var id = entry[0], preview = entry[1];
      editorSounds.delete(id);
      if (preview.handle) { stop(preview.handle); }
      preview.target.invokeMethodAsync('EditorPreviewEnded').catch(function () { });
    });
  }

  function editorId() { return ++editorNext; }

  root.StreamStudioSound = { play: play, stop: stop, loadEditor: loadEditor, drawEditor: drawEditor, previewEditor: previewEditor, stopEditor: stopEditor, stopAllEditorSounds: stopAllEditorSounds, editorId: editorId };
})();
