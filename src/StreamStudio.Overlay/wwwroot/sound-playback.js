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
    var baseVolume = level > 1 ? 1 : level, gainLevel = level > 1 ? level : 1;
    var ac, source, gain, limiter, timer, finished = false, ready = false, started = false, duration = Infinity;
    var handle = { audio: audio, stop: stop };

    function finish(ok, notify) {
      if (finished) { return; }
      finished = true;
      if (timer !== undefined) { clearInterval(timer); }
      try { audio.pause(); } catch (_) { }
      if (source) { try { source.disconnect(); } catch (_) { } }
      if (gain) { try { gain.disconnect(); } catch (_) { } }
      if (limiter) { try { limiter.disconnect(); } catch (_) { } }
      if (notify === false) { return; }
      if (ok) { if (onEnd) { onEnd(); } } else if (onError) { onError(); }
    }

    function stop(notify) { finish(false, notify !== true ? false : true); }

    function selectedEnd() {
      return range.end === null ? duration : Math.min(range.end, duration);
    }

    function fadeLength() {
      return Math.min(.004, (selectedEnd() - range.start) / 2);
    }

    function envelope(position) {
      var fade = fadeLength(), end = selectedEnd();
      if (fade <= 0 || position < range.start || position >= end) { return 0; }
      return Math.min(1, (position - range.start) / fade, (end - position) / fade);
    }

    function syncEnvelope() {
      if (!started || finished) { return; }
      var position = number(audio.currentTime, range.start), end = selectedEnd(), fade = fadeLength();
      var rate = number(audio.playbackRate, 1);
      if (rate <= 0) { rate = 1; }
      if (!gain) { audio.volume = baseVolume * envelope(position); return; }

      // AudioParam ramps are on the audio clock, not the much coarser media timeupdate/polling clock.
      var now = number(ac.currentTime, 0), param = gain.gain;
      param.cancelScheduledValues(now);
      param.setValueAtTime(gainLevel * envelope(position), now);
      if (position < range.start) {
        param.setValueAtTime(0, now + (range.start - position) / rate);
        param.linearRampToValueAtTime(gainLevel, now + (range.start + fade - position) / rate);
      } else if (position < range.start + fade) {
        param.linearRampToValueAtTime(gainLevel, now + (range.start + fade - position) / rate);
      }
      if (Number.isFinite(end) && position < end) {
        if (position < end - fade) { param.setValueAtTime(gainLevel, now + (end - fade - position) / rate); }
        param.linearRampToValueAtTime(0, now + (end - position) / rate);
      }
    }

    function checkEnd() {
      if (!ready || finished) { return; }
      if (!gain) { syncEnvelope(); }
      if (range.end !== null && audio.currentTime >= range.end) { finish(true); }
    }

    function startTimer() {
      if (timer !== undefined || !ready || finished) { return; }
      if ((!gain && started) || (range.end !== null && range.end < duration)) {
        timer = setInterval(checkEnd, gain ? 20 : 4);
      }
    }

    function setStart() {
      if (ready || finished) { return; }
      ready = true;
      duration = Number.isFinite(audio.duration) ? audio.duration : Infinity;
      if (range.start >= duration || range.end !== null && range.end <= range.start) { finish(true); return; }
      try { if (range.start > 0) { audio.currentTime = range.start; } } catch (_) { }
      startTimer();
      if (!gain) { started = true; syncEnvelope(); startTimer(); }
      else if (started) { syncEnvelope(); }
    }

    function playing() {
      if (finished) { return; }
      started = true;
      syncEnvelope();
      startTimer();
    }

    function updateDuration() {
      if (!ready || finished) { return; }
      var next = Number.isFinite(audio.duration) ? audio.duration : Infinity;
      if (next === duration) { return; }
      duration = next;
      if (range.start >= duration) { finish(true); return; }
      if (started) { syncEnvelope(); }
      startTimer();
    }

    audio.preload = 'auto';
    audio.volume = baseVolume;
    try {
      ac = audioContext();
      // Ordinary media can autoplay where Web Audio is still suspended (for example in OBS).
      if (ac && (level > 1 || !ac.state || ac.state === 'running')) {
        source = ac.createMediaElementSource(audio);
        gain = ac.createGain();
        gain.gain.value = gainLevel;
        if (gain.gain.setValueAtTime) { gain.gain.setValueAtTime(0, number(ac.currentTime, 0)); }
        if (level > 1) {
          limiter = ac.createDynamicsCompressor();
          limiter.threshold.value = -1;
          limiter.knee.value = 0;
          limiter.ratio.value = 20;
          limiter.attack.value = 0.001;
          limiter.release.value = 0.1;
          source.connect(gain); gain.connect(limiter); limiter.connect(ac.destination);
        } else {
          source.connect(gain); gain.connect(ac.destination);
        }
        if (ac.state === 'suspended') { var resume = ac.resume(); if (resume && resume.catch) { resume.catch(function () { }); } }
        if (!gain.gain.cancelScheduledValues || !gain.gain.linearRampToValueAtTime) { throw new Error('Audio gain ramps are not available.'); }
      }
    } catch (_) {
      if (source) { try { source.disconnect(); } catch (_) { } }
      if (gain) { try { gain.disconnect(); } catch (_) { } }
      if (limiter) { try { limiter.disconnect(); } catch (_) { } }
      source = gain = limiter = null;
    }
    function listen(name, callback) { if (audio.addEventListener) { audio.addEventListener(name, callback); } else { audio['on' + name] = callback; } }
    listen('loadedmetadata', setStart);
    listen('durationchange', updateDuration);
    listen('playing', playing);
    listen('seeked', function () { if (started) { playing(); } });
    listen('ratechange', syncEnvelope);
    listen('timeupdate', checkEnd);
    listen('ended', function () { finish(true); });
    listen('error', function () { finish(false); });
    if (audio.readyState >= 1) { setStart(); }
    else if (range.start > 0) { try { audio.currentTime = range.start; } catch (_) { } }
    if (finished) { return handle; }
    var promise;
    try { promise = audio.play(); } catch (error) { finish(false, false); throw error; }
    if (promise && promise.catch) { promise.catch(function () { if (!finished) { finish(false); } }); }
    return handle;
  }

  function stop(handle) {
    if (handle) { handle.stop(); }
  }

  async function loadEditor(url, canvas) {
    var ac = audioContext();
    if (!ac) { throw new Error('Sound editing is not available in this browser.'); }
    var metadata = new Audio();
    try {
      metadata.preload = 'metadata';
      var duration = await new Promise(function (resolve, reject) {
        metadata.addEventListener('loadedmetadata', function () { resolve(metadata.duration); });
        metadata.addEventListener('error', function () { reject(new Error('The sound file could not be opened.')); });
        metadata.crossOrigin = 'anonymous';
        metadata.src = url;
      });
      if (!Number.isFinite(duration) || duration <= 0 || duration > 600) {
        throw new Error('This sound is too long to open safely in the editor.');
      }
    } finally {
      try { metadata.pause(); } catch (_) { }
      try { metadata.removeAttribute('src'); } catch (_) { }
    }
    var response = await fetch(url);
    if (!response.ok) { throw new Error('The sound file could not be opened.'); }
    var data = await response.arrayBuffer();
    var buffer = await ac.decodeAudioData(data);
    var duration = buffer.duration;
    if (!Number.isFinite(duration) || duration <= 0) { throw new Error('The sound has no playable audio.'); }
    if (duration > 600 || buffer.length * buffer.numberOfChannels * 4 > 256 * 1024 * 1024) {
      throw new Error('This sound is too long to open safely in the editor.');
    }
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
