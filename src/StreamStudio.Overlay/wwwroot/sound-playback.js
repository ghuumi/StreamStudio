(function () {
  'use strict';

  var context;
  var editorBars = new WeakMap();
  var editorSounds = new Map();
  var editorNext = 0;
  var editorFileBytes = 20 * 1024 * 1024;
  var editorDecodedBytes = 48 * 1024 * 1024;
  var editorSeconds = 120;
  var editorChannels = 8;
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
    var baseVolume = level > 1 ? 1 : level, gainLevel = level;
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
        // A media source's element volume is not a reliable volume stage once Web Audio owns it.
        audio.volume = 1;
      }
    } catch (_) {
      if (source) { try { source.disconnect(); } catch (_) { } }
      if (gain) { try { gain.disconnect(); } catch (_) { } }
      if (limiter) { try { limiter.disconnect(); } catch (_) { } }
      source = gain = limiter = null;
      audio.volume = baseVolume;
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

  function text(data, offset, value) {
    if (offset + value.length > data.length) { return false; }
    for (var i = 0; i < value.length; i++) { if (data[offset + i] !== value.charCodeAt(i)) { return false; } }
    return true;
  }

  function uint16(data, offset, little) {
    return little ? data[offset] + data[offset + 1] * 256 : data[offset] * 256 + data[offset + 1];
  }

  function uint32(data, offset, little) {
    var a = uint16(data, offset, little), b = uint16(data, offset + 2, little);
    return little ? a + b * 65536 : a * 65536 + b;
  }

  function uint64(data, offset) {
    var low = uint32(data, offset, true), high = uint32(data, offset + 4, true);
    return high > 0x1fffff ? null : high * 4294967296 + low;
  }

  async function readEditorFile(url) {
    var response = await fetch(url);
    if (!response.ok) { throw new Error('The sound file could not be opened.'); }
    var size = Number(response.headers && response.headers.get ? response.headers.get('Content-Length') : 0);
    if (size > editorFileBytes) { throw new Error('The sound file is too large to edit.'); }
    if (!response.body || !response.body.getReader) {
      var data = await response.arrayBuffer();
      if (data.byteLength > editorFileBytes) { throw new Error('The sound file is too large to edit.'); }
      return new Uint8Array(data);
    }
    var reader = response.body.getReader(), chunks = [], total = 0;
    try {
      while (true) {
        var chunk = await reader.read();
        if (chunk.done) { break; }
        total += chunk.value.byteLength;
        if (total > editorFileBytes) { await reader.cancel(); throw new Error('The sound file is too large to edit.'); }
        chunks.push(chunk.value);
      }
    } finally { reader.releaseLock(); }
    var bytes = new Uint8Array(total), offset = 0;
    for (var i = 0; i < chunks.length; i++) { bytes.set(chunks[i], offset); offset += chunks[i].byteLength; }
    return bytes;
  }

  function wavInfo(data) {
    if (data.length < 12 || !text(data, 0, 'RIFF') || !text(data, 8, 'WAVE')) { return null; }
    var format = null, size = null, offset = 12;
    while (offset + 8 <= data.length && offset <= 1024 * 1024) {
      var length = uint32(data, offset + 4, true), start = offset + 8;
      if (start + length > data.length) { return null; }
      if (text(data, offset, 'fmt ') && length >= 16) {
        format = { type: uint16(data, start, true), channels: uint16(data, start + 2, true), rate: uint32(data, start + 4, true),
          byteRate: uint32(data, start + 8, true), align: uint16(data, start + 12, true), pcm: false };
        format.pcm = format.type === 1 || format.type === 3 || format.type === 0xfffe && length >= 40;
      } else if (text(data, offset, 'data')) { size = length; }
      if (format && size !== null) {
        if (!format.channels || !format.rate || !format.byteRate || !format.align || !size) { return null; }
        var duration = Math.max(size / format.byteRate, size / (format.rate * format.align));
        return { duration: duration, channels: format.channels, rate: format.rate, decode: format.pcm };
      }
      offset = start + length + (length % 2);
    }
    return null;
  }

  function mp3Frame(data, offset) {
    if (offset + 4 > data.length || data[offset] !== 0xff || (data[offset + 1] & 0xe0) !== 0xe0) { return null; }
    var version = (data[offset + 1] >> 3) & 3, layer = (data[offset + 1] >> 1) & 3;
    var bitrate = data[offset + 2] >> 4, rate = (data[offset + 2] >> 2) & 3, padding = (data[offset + 2] >> 1) & 1;
    if (version === 1 || layer !== 1 || bitrate === 0 || bitrate === 15 || rate === 3) { return null; }
    var rates = [44100, 48000, 32000], bitrates = version === 3 ? [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320] : [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
    var sampleRate = rates[rate] / (version === 3 ? 1 : version === 2 ? 2 : 4);
    var size = Math.floor((version === 3 ? 144000 : 72000) * bitrates[bitrate] / sampleRate) + padding;
    if (offset + size > data.length) { return null; }
    return { size: size, duration: (version === 3 ? 1152 : 576) / sampleRate, rate: sampleRate, channels: (data[offset + 3] >> 6) === 3 ? 1 : 2 };
  }

  function mp3Info(data) {
    var offset = 0;
    if (text(data, 0, 'ID3') && data.length >= 10) {
      if ((data[6] | data[7] | data[8] | data[9]) & 0x80) { return null; }
      offset = 10 + ((data[6] << 21) | (data[7] << 14) | (data[8] << 7) | data[9]);
      if ((data[5] & 0x10) && data[3] === 4) { offset += 10; }
    }
    if (offset >= data.length) { return null; }
    var frame = mp3Frame(data, offset), limit = Math.min(data.length, offset + 65536);
    while (!frame && offset < limit) { frame = mp3Frame(data, ++offset); }
    if (!frame) { return null; }
    var duration = 0, channels = frame.channels, rate = frame.rate, frames = 0;
    while (frame) {
      duration += frame.duration;
      channels = Math.max(channels, frame.channels);
      rate = Math.max(rate, frame.rate);
      frames++;
      offset += frame.size;
      if (offset === data.length) { break; }
      frame = mp3Frame(data, offset);
      if (!frame) {
        if (offset + 128 === data.length && text(data, offset, 'TAG')) { break; }
        if (data.length - offset <= 1024) {
          var zeros = true;
          for (var i = offset; i < data.length; i++) { if (data[i] !== 0) { zeros = false; break; } }
          if (zeros) { break; }
        }
        return null;
      }
    }
    return frames ? { duration: duration, channels: channels, rate: rate, decode: true } : null;
  }

  function oggInfo(data) {
    if (!text(data, 0, 'OggS')) { return null; }
    var offset = 0, serial = null, audio = null, granule = 0, ended = false, packetNumber = 0, packetBytes = 0, packetHead = [], samples = 0;
    while (offset + 27 <= data.length) {
      if (!text(data, offset, 'OggS') || data[offset + 4] !== 0) { return null; }
      var current = uint32(data, offset + 14, true), segments = data[offset + 26], packet = offset + 27 + segments;
      if (packet > data.length) { return null; }
      var end = packet;
      for (var i = 0; i < segments; i++) { end += data[offset + 27 + i]; }
      if (end > data.length) { return null; }
      if (serial === null) { serial = current; }
      if (current !== serial) { return null; }
      if ((data[offset + 5] & 1) === 0 && packetBytes) { return null; }
      var position = uint64(data, offset + 6);
      if (position !== null && position !== 0xffffffffffffffff && position > granule) { granule = position; }
      if (data[offset + 5] & 4) { ended = true; }
      if (!audio && packet < end) {
        if (text(data, packet, 'OpusHead') && end - packet >= 19) {
          audio = { channels: data[packet + 9], rate: 48000, preskip: uint16(data, packet + 10, true), opus: true };
        } else if (text(data, packet, '\x01vorbis') && end - packet >= 30) {
          var block = data[packet + 28], small = block & 15, large = block >> 4;
          audio = { channels: data[packet + 11], rate: uint32(data, packet + 12, true), preskip: 0, opus: false,
            block: small >= 6 && large >= small && large <= 13 ? Math.pow(2, large) : 0 };
        }
      }
      var cursor = packet;
      for (var j = 0; j < segments; j++) {
        var length = data[offset + 27 + j];
        if (packetHead.length < 2 && length) {
          var first = Math.min(length, 2 - packetHead.length);
          for (var k = 0; k < first; k++) { packetHead.push(data[cursor + k]); }
        }
        packetBytes += length;
        cursor += length;
        if (length < 255) {
          if (audio && packetBytes && packetNumber >= (audio.opus ? 2 : 3)) {
            if (audio.opus) {
              var config = packetHead[0] >> 3, code = packetHead[0] & 3, frames = code === 3 ? (packetHead[1] || 0) & 63 : code === 0 ? 1 : 2;
              var frame = config < 12 ? [10, 20, 40, 60][config % 4] : config < 16 ? [10, 20][config % 2] : [2.5, 5, 10, 20][config % 4];
              samples += frames * frame * audio.rate / 1000;
            } else { samples += audio.block; }
          }
          packetNumber++;
          packetBytes = 0;
          packetHead = [];
        }
      }
      offset = end;
    }
    if (!audio || !audio.channels || !audio.rate || !ended || granule <= audio.preskip) { return null; }
    return { duration: (granule - audio.preskip) / audio.rate, channels: audio.channels, rate: audio.rate,
      decode: audio.opus || audio.block > 0, boundedDuration: samples / audio.rate, exact: audio.opus };
  }

  function editorBudget(info, ac) {
    var rate = Math.max(48000, info.rate, number(ac && ac.sampleRate, 48000));
    var duration = Math.max(info.duration, info.boundedDuration || 0);
    return info.decode && info.channels <= editorChannels && duration <= editorSeconds &&
      Math.ceil(duration * rate) * info.channels * 4 <= editorDecodedBytes;
  }

  function mediaDuration(url) {
    return new Promise(function (resolve, reject) {
      var audio = new Audio(), timer, settled = false;
      function finish(duration) {
        if (settled) { return; }
        settled = true;
        clearTimeout(timer);
        audio.removeEventListener('loadedmetadata', loaded); audio.removeEventListener('durationchange', loaded); audio.removeEventListener('error', failed);
        if (audio.removeAttribute) { audio.removeAttribute('src'); if (audio.load) { audio.load(); } }
        if (duration) { resolve(duration); } else { reject(new Error('The sound has no playable audio.')); }
      }
      function loaded() {
        var duration = audio.duration;
        if (Number.isFinite(duration) && duration > 0) { finish(duration); }
      }
      function failed() { finish(null); }
      timer = setTimeout(failed, 10000);
      audio.preload = 'metadata';
      audio.crossOrigin = 'anonymous';
      audio.addEventListener('loadedmetadata', loaded); audio.addEventListener('durationchange', loaded); audio.addEventListener('error', failed);
      audio.src = url;
      if (audio.readyState >= 1) { loaded(); }
      if (audio.load) { audio.load(); }
    });
  }

  async function loadEditor(url, canvas) {
    editorBars.delete(canvas);
    drawEditor(canvas, 0, 0, 0);
    var data = await readEditorFile(url);
    var info = wavInfo(data) || oggInfo(data) || mp3Info(data);
    var ac;
    try { ac = audioContext(); } catch (_) { }
    if (info && (!Number.isFinite(info.duration) || info.duration <= 0)) { info = null; }
    var duration = info ? (info.exact ? Math.max(info.duration, info.boundedDuration || 0) : info.duration) : await mediaDuration(url);
    if (!Number.isFinite(duration) || duration <= 0) { throw new Error('The sound has no playable audio.'); }
    if (!ac || !info || !editorBudget(info, ac)) { return { duration: duration, waveform: false }; }
    try {
      // decodeAudioData may detach its input. The format preflight above bounds both the output and duration.
      var buffer = await ac.decodeAudioData(data.buffer);
      if (!Number.isFinite(buffer.duration) || buffer.duration <= 0 || !buffer.length || !buffer.numberOfChannels) { return { duration: duration, waveform: false }; }
      if (buffer.numberOfChannels > editorChannels || buffer.length * buffer.numberOfChannels * 4 > editorDecodedBytes ||
        buffer.duration > editorSeconds) { return { duration: buffer.duration, waveform: false }; }
      duration = buffer.duration;
      var channels = [];
      for (var c = 0; c < buffer.numberOfChannels; c++) { channels.push(buffer.getChannelData(c)); }
      var bars = [];
      for (var i = 0; i < 96; i++) {
        var from = Math.floor(i * buffer.length / 96);
        var to = Math.min(buffer.length, Math.max(from + 1, Math.floor((i + 1) * buffer.length / 96)));
        var peak = 0;
        var step = Math.max(1, Math.floor((to - from) / 100));
        for (var j = from; j < to; j += step) {
          for (var k = 0; k < channels.length; k++) { peak = Math.max(peak, Math.abs(channels[k][j] || 0)); }
        }
        bars.push(peak);
      }
      editorBars.set(canvas, bars);
      drawEditor(canvas, duration, 0, duration);
      return { duration: duration, waveform: true };
    } catch (_) {
      return { duration: duration, waveform: false };
    }
  }

  function drawEditor(canvas, duration, start, end) {
    if (!canvas) { return; }
    var width = canvas.width, height = canvas.height;
    var ctx = canvas.getContext('2d');
    if (!ctx) { return; }
    ctx.clearRect(0, 0, width, height);
    var bars = editorBars.get(canvas);
    if (!bars) { return; }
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
