import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source = readFileSync(new URL('../../../src/StreamStudio.Overlay/wwwroot/sound-playback.js', import.meta.url), 'utf8');

function near(actual, expected) { assert.ok(Math.abs(actual - expected) < 1e-10, `${actual} should be near ${expected}`); }

function setup(options = {}) {
  const audios = [], nodes = [], timers = new Map(), results = [];
  let next = 0;
  class Audio {
    constructor(url) { this.volume = 1; this.currentTime = 0; this.duration = options.mediaDuration ?? 10; this.readyState = 0; this.events = {}; this.assignments = []; if (url !== undefined) { this.src = url; } audios.push(this); }
    set crossOrigin(value) { this.assignments.push(['crossOrigin', value]); this.cors = value; }
    get crossOrigin() { return this.cors; }
    set src(value) { this.assignments.push(['src', value]); this.url = value; }
    get src() { return this.url; }
    addEventListener(name, fn) { this.events[name] = fn; }
    removeEventListener(name, fn) { if (this.events[name] === fn) delete this.events[name]; }
    removeAttribute(name) { if (name === 'src') this.url = ''; }
    load() { if (options.autoMetadata) this.emit('loadedmetadata'); }
    play() { if (options.playThrows) throw new Error('cannot start'); return Promise.resolve(); }
    pause() { this.paused = true; }
    emit(name) { this.events[name]?.(); }
  }
  function param(value) {
    return { value, events: [], setValueAtTime(value, time) { this.events.push(['set', value, time]); },
      linearRampToValueAtTime(value, time) { this.events.push(['ramp', value, time]); },
      cancelScheduledValues(time) { this.events.push(['cancel', time]); } };
  }
  const ac = {
    state: options.suspended ? 'suspended' : 'running', currentTime: 8, resume() { this.state = 'running'; return Promise.resolve(); },
    createMediaElementSource(audio) { const node = { audio, connect(value) { node.to = value; }, disconnect() { this.disconnected = true; } }; nodes.push(node); return node; },
    createGain() { const node = { gain: param(1), connect(value) { node.to = value; }, disconnect() { this.disconnected = true; } }; nodes.push(node); return node; },
    createDynamicsCompressor() { const node = { threshold: {}, knee: {}, ratio: {}, attack: {}, release: {}, connect(value) { node.to = value; }, disconnect() { this.disconnected = true; } }; nodes.push(node); return node; },
    sampleRate: options.sampleRate ?? 48000,
    decodeAudioData(data) { if (options.decode) return options.decode(data); throw new Error('unexpected decode'); },
    destination: {},
  };
  const sandbox = { Audio, window: options.noContext ? {} : { AudioContext: function () { return ac; } }, document: { addEventListener() {} },
    setInterval(fn) { const id = ++next; timers.set(id, fn); return id; }, clearInterval(id) { timers.delete(id); },
    setTimeout() { return ++next; }, clearTimeout() {},
    fetch: options.fetch || (() => { throw new Error('unexpected fetch'); }) };
  vm.runInNewContext(source, sandbox);
  const api = sandbox.window.StreamStudioSound;
  const tick = () => { for (const fn of timers.values()) fn(); };
  return { api, audios, nodes, results, tick, ac, timers };
}

function response(data, length) {
  return { ok: true, headers: { get() { return length; } }, arrayBuffer: async () => data.buffer.slice(data.byteOffset, data.byteOffset + data.byteLength) };
}

function canvas() {
  const calls = [], context = { clearRect(...args) { calls.push(['clear', ...args]); }, fillRect(...args) { calls.push(['fill', ...args]); } };
  return { width: 576, height: 64, calls, getContext() { return context; } };
}

function wav(channels, rate, samples, type = 1) {
  const bytes = new Uint8Array(44 + samples * channels * 2), view = new DataView(bytes.buffer);
  for (const [offset, value] of [[0, 'RIFF'], [8, 'WAVE'], [12, 'fmt '], [36, 'data']]) for (let i = 0; i < 4; i++) bytes[offset + i] = value.charCodeAt(i);
  view.setUint32(4, bytes.length - 8, true); view.setUint32(16, 16, true);
  view.setUint16(20, type, true); view.setUint16(22, channels, true); view.setUint32(24, rate, true);
  view.setUint32(28, rate * channels * 2, true); view.setUint16(32, channels * 2, true); view.setUint16(34, 16, true);
  view.setUint32(40, samples * channels * 2, true);
  return bytes;
}

function mp3(count, bitrate = 9, version = 3, mono = false) {
  const rate = 44100 / (version === 3 ? 1 : 2);
  const bitrates = version === 3 ? [0, 32, 40, 48, 56, 64, 80, 96, 112, 128] : [0, 8, 16, 24, 32, 40, 48, 56, 64, 80];
  const size = Math.floor((version === 3 ? 144000 : 72000) * bitrates[bitrate] / rate);
  const bytes = new Uint8Array(count * size);
  for (let i = 0; i < count; i++) {
    bytes[i * size] = 0xff; bytes[i * size + 1] = 0xe1 | (version << 3) | 2;
    bytes[i * size + 2] = bitrate << 4; bytes[i * size + 3] = mono ? 0xc0 : 0;
  }
  return bytes;
}

function ogg(channels, duration, type = 'opus', audioPackets = []) {
  const header = new Uint8Array(type === 'opus' ? 19 : 30);
  const magic = type === 'opus' ? 'OpusHead' : '\x01vorbis';
  for (let i = 0; i < magic.length; i++) header[i] = magic.charCodeAt(i);
  const view = new DataView(header.buffer);
  if (type === 'opus') { header[9] = channels; view.setUint16(10, 312, true); }
  else { header[11] = channels; view.setUint32(12, 48000, true); header[28] = 0xb8; header[29] = 1; }
  function page(sequence, flags, granule, packets = []) {
    const bytes = new Uint8Array(27 + packets.length + packets.reduce((sum, packet) => sum + packet.length, 0)), page = new DataView(bytes.buffer);
    for (let i = 0; i < 4; i++) bytes[i] = 'OggS'.charCodeAt(i);
    bytes[5] = flags; page.setUint32(6, granule, true); page.setUint32(14, 1, true); page.setUint32(18, sequence, true);
    bytes[26] = packets.length;
    let offset = 27 + packets.length;
    for (const [i, packet] of packets.entries()) { bytes[27 + i] = packet.length; bytes.set(packet, offset); offset += packet.length; }
    return bytes;
  }
  const pages = [page(0, 2, 0, [header, new Uint8Array([0])])];
  for (let i = 0; i < audioPackets.length; i += 200) pages.push(page(pages.length, 0, 0, audioPackets.slice(i, i + 200)));
  pages.push(page(pages.length, 4, duration * 48000 + (type === 'opus' ? 312 : 0)));
  return Uint8Array.from(pages.flatMap(page => [...page]));
}

function decoded(duration = 10, channels = 2) {
  return { duration, numberOfChannels: channels, length: 96, getChannelData(channel) { return Float32Array.from({ length: 96 }, (_, i) => i === 48 && channel === 0 ? .75 : 0); } };
}

test('editor decodes bounded WAV and draws peaks across channels', async () => {
  let calls = 0;
  const data = wav(2, 48000, 48000);
  const { api } = setup({ fetch: async () => response(data), decode: async input => { calls++; assert.equal(input.byteLength, data.length); return decoded(1); } });
  const target = canvas();
  assert.deepEqual({ ...await api.loadEditor('/sound.wav', target) }, { duration: 1, waveform: true });
  assert.equal(calls, 1);
  assert.equal(target.calls.filter(call => call[0] === 'fill').length, 96);
  assert.ok(target.calls.some(call => call[0] === 'fill' && call[4] === 42));
});

test('long WAV and high channel WAV never decode but remain editable', async () => {
  for (const [data, duration] of [[wav(1, 8000, 121 * 8000), 121], [wav(9, 48000, 48000), 1]]) {
    const { api } = setup({ fetch: async () => response(data) });
    assert.deepEqual({ ...await api.loadEditor('/sound.wav', canvas()) }, { duration, waveform: false });
  }
});

test('compressed duration and channels are preflighted independently of import size', async () => {
  const data = mp3(4800);
  assert.ok(data.length < 20 * 1024 * 1024);
  const { api } = setup({ fetch: async () => response(data) });
  const result = await api.loadEditor('/sound.mp3', canvas());
  assert.ok(result.duration > 120);
  assert.equal(result.waveform, false);
  const short = mp3(10);
  let calls = 0;
  const safe = setup({ fetch: async () => response(short), decode: async () => { calls++; return decoded(.26); } });
  assert.deepEqual({ ...await safe.api.loadEditor('/sound.mp3', canvas()) }, { duration: .26, waveform: true });
  assert.equal(calls, 1);
});

test('ID3 and MPEG-2 mono MP3 headers are recognized without trusting a misleading duration', async () => {
  const data = mp3(10, 1, 2, true);
  const id3 = new Uint8Array(10 + data.length);
  id3.set([0x49, 0x44, 0x33, 4, 0, 0, 0, 0, 0, 0]); id3.set(data, 10);
  const { api } = setup({ fetch: async () => response(id3), decode: async () => decoded(.26, 1) });
  assert.deepEqual({ ...await api.loadEditor('/sound.mp3', canvas()) }, { duration: .26, waveform: true });
});

test('Ogg Opus and Vorbis use their own channel count and granule duration before decoding', async () => {
  for (const type of ['opus', 'vorbis']) {
    let calls = 0;
    const safe = setup({ fetch: async () => response(ogg(2, 10, type)), decode: async () => { calls++; return decoded(10); } });
    assert.deepEqual({ ...await safe.api.loadEditor('/sound.ogg', canvas()) }, { duration: 10, waveform: true });
    assert.equal(calls, 1);
    for (const [channels, duration] of [[6, 150], [9, 1], [2, 130], [8, 100]]) {
      const risky = setup({ fetch: async () => response(ogg(channels, duration, type)) });
      assert.deepEqual({ ...await risky.api.loadEditor('/sound.ogg', canvas()) }, { duration, waveform: false });
    }
  }
});

test('Ogg Opus packet duration independently bounds a misleading short granule', async () => {
  const packets = Array.from({ length: 2100 }, () => new Uint8Array([24, 0]));
  const { api } = setup({ fetch: async () => response(ogg(2, 1, 'opus', packets)) });
  assert.deepEqual({ ...await api.loadEditor('/sound.ogg', canvas()) }, { duration: 126, waveform: false });
});

test('unknown or unsupported formats and decoder failures retain media editing without a waveform', async () => {
  const data = new Uint8Array([1, 2, 3]);
  const { api } = setup({ fetch: async () => response(data), mediaDuration: 75, autoMetadata: true });
  assert.deepEqual({ ...await api.loadEditor('/sound.ogg', canvas()) }, { duration: 75, waveform: false });
  const broken = setup({ fetch: async () => response(wav(2, 48000, 48000)), decode: async () => { throw new Error('unsupported codec'); } });
  assert.deepEqual({ ...await broken.api.loadEditor('/sound.wav', canvas()) }, { duration: 1, waveform: false });
  const unsupported = setup({ fetch: async () => response(wav(2, 48000, 48000, 6)) });
  assert.deepEqual({ ...await unsupported.api.loadEditor('/sound.wav', canvas()) }, { duration: 1, waveform: false });
  const unavailable = setup({ noContext: true, fetch: async () => response(wav(2, 48000, 48000)) });
  assert.deepEqual({ ...await unavailable.api.loadEditor('/sound.wav', canvas()) }, { duration: 1, waveform: false });
});

test('missing media fails clearly and oversized encoded input is checked before and during reading', async () => {
  const { api } = setup({ fetch: async () => response(new Uint8Array([1, 2, 3]), 20 * 1024 * 1024 + 1) });
  await assert.rejects(api.loadEditor('/sound.mp3', canvas()), /too large/);
  let cancelled = false;
  const stream = setup({ fetch: async () => ({ ok: true, headers: { get() { return null; } }, body: { getReader() {
    return { async read() { return { value: { byteLength: 20 * 1024 * 1024 + 1 } }; }, async cancel() { cancelled = true; }, releaseLock() {} };
  } } }) });
  await assert.rejects(stream.api.loadEditor('/sound.mp3', canvas()), /too large/);
  assert.equal(cancelled, true);
  const missing = setup({ fetch: async () => ({ ok: false }) });
  await assert.rejects(missing.api.loadEditor('/sound.mp3', canvas()), /could not be opened/);
});

test('trim seeks before playback and stops at the selected end, without rewriting the source', () => {
  const { api, audios, tick, results } = setup();
  api.play('/original.mp3', .5, { startSeconds: 2, endSeconds: 4 }, () => results.push('end'), () => results.push('error'));
  const audio = audios[0];
  assert.equal(audio.src, '/original.mp3');
  assert.equal(audio.volume, 1);
  assert.equal(audio.currentTime, 2);
  audio.emit('loadedmetadata');
  audio.currentTime = 3.9; tick();
  assert.deepEqual(results, []);
  audio.currentTime = 4; tick();
  assert.deepEqual(results, ['end']);
  assert.equal(audio.paused, true);
  audio.emit('ended');
  assert.deepEqual(results, ['end']);
});

test('recorded sound volume is applied by Web Audio at and below full scale', () => {
  for (const level of [0, .25, 1, 1.75]) {
    const { api, audios, nodes } = setup();
    api.play('/recorded.wav', level);
    assert.equal(audios[0].volume, 1);
    assert.equal(nodes[1].gain.value, level);
  }
});

test('anonymous CORS is set before assigning app preview and remote overlay sources, including boosted playback', () => {
  const { api, audios, nodes, ac } = setup();
  const sources = ['https://streamstudio-media.example/a%20b.mp3', '/media/a%20b.mp3?token=overlay', 'https://overlay.example/media/a.mp3?token=overlay'];
  for (const [index, url] of sources.entries()) {
    api.play(url, index === 2 ? .5 : 1.75);
    const audio = audios[index];
    assert.deepEqual(audio.assignments, [['crossOrigin', 'anonymous'], ['src', url]]);
    assert.equal(audio.src, url);
    assert.equal(audio.crossOrigin, 'anonymous');
  }
  assert.equal(nodes[0].audio, audios[0]);
  assert.equal(nodes[1].gain.value, 1.75);
  assert.equal(nodes[3].audio, audios[1]);
  assert.equal(nodes[4].gain.value, 1.75);
  assert.equal(nodes[6].audio, audios[2]);
  assert.equal(nodes[7].gain.value, .5);
  assert.equal(nodes[7].to, ac.destination);
  assert.equal(nodes.length, 8);
});

test('normal and boosted playback fade selected boundaries in the audio clock without changing the source', () => {
  for (const level of [.5, 1.75]) {
    const { api, audios, nodes, ac } = setup();
    api.play('/original.wav', level, { startSeconds: 2, endSeconds: 4 });
    const audio = audios[0], gain = nodes[1].gain;
    assert.equal(audio.volume, 1);
    assert.deepEqual(gain.events, [['set', 0, 8]]);
    audio.emit('loadedmetadata');
    audio.emit('playing');
    const base = level;
    assert.deepEqual(gain.events.slice(1), [
      ['cancel', 8], ['set', 0, 8], ['ramp', base, 8.004],
      ['set', base, 9.996], ['ramp', 0, 10],
    ]);
    assert.equal(nodes[0].audio, audio);
    assert.equal(nodes[1].to, level > 1 ? nodes[2] : ac.destination);
    assert.equal(audio.src, '/original.wav');
    assert.equal(audio.currentTime, 2);
    assert.equal(audio.volume, 1);
  }
});

test('full capture fades at the natural end and an end past the capture fades at its duration', () => {
  for (const trim of [null, { startSeconds: 0, endSeconds: 20 }]) {
    const { api, audios, nodes, results } = setup();
    api.play('/recorded.wav', 1, trim, () => results.push('end'));
    const audio = audios[0], gain = nodes[1].gain;
    audio.emit('loadedmetadata');
    audio.emit('playing');
    assert.deepEqual(gain.events.slice(1, 4), [['cancel', 8], ['set', 0, 8], ['ramp', 1, 8.004]]);
    assert.deepEqual(gain.events[4].slice(0, 2), ['set', 1]);
    near(gain.events[4][2], 17.996);
    assert.deepEqual(gain.events[5], ['ramp', 0, 18]);
    audio.emit('ended');
    assert.deepEqual(results, ['end']);
    assert.equal(nodes[0].disconnected, true);
    assert.equal(nodes[1].disconnected, true);
  }
});

test('the end fade is scheduled when media discovers its duration after playback starts', () => {
  const { api, audios, nodes } = setup();
  api.play('/recorded.wav', 1);
  const audio = audios[0], gain = nodes[1].gain;
  audio.duration = Infinity;
  audio.emit('loadedmetadata');
  audio.emit('playing');
  assert.equal(gain.events.some(event => event[0] === 'ramp' && event[1] === 0), false);
  audio.duration = 10;
  audio.emit('durationchange');
  assert.deepEqual(gain.events.slice(-2)[0].slice(0, 2), ['set', 1]);
  near(gain.events.slice(-2)[0][2], 17.996);
  assert.deepEqual(gain.events.slice(-1)[0], ['ramp', 0, 18]);
});

test('short selections split the fade and later playback does not overlap the envelope', () => {
  const { api, audios, nodes } = setup();
  api.play('/short.wav', 1, { startSeconds: 1, endSeconds: 1.006 });
  const audio = audios[0], gain = nodes[1].gain;
  audio.emit('loadedmetadata');
  audio.emit('playing');
  assert.deepEqual(gain.events.slice(1), [
    ['cancel', 8], ['set', 0, 8], ['ramp', 1, 8.003],
    ['set', 1, 8.003], ['ramp', 0, 8.006],
  ]);
  audio.currentTime = 1.004;
  audio.emit('seeked');
  const last = gain.events.slice(-3);
  assert.deepEqual(last[0], ['cancel', 8]);
  assert.equal(last[1][0], 'set');
  near(last[1][1], 2 / 3);
  assert.equal(last[1][2], 8);
  assert.equal(last[2][0], 'ramp');
  assert.equal(last[2][1], 0);
  near(last[2][2], 8.002);
});

test('fallback volume fades for both selected boundaries when Web Audio is unavailable', () => {
  const { api, audios, tick, results } = setup({ noContext: true });
  api.play('/original.wav', .5, { startSeconds: 2, endSeconds: 4 }, () => results.push('end'));
  const audio = audios[0];
  assert.equal(audio.volume, .5);
  audio.emit('loadedmetadata');
  assert.equal(audio.volume, 0);
  audio.currentTime = 2.002; tick();
  near(audio.volume, .25);
  audio.currentTime = 2.004; tick();
  assert.equal(audio.volume, .5);
  audio.currentTime = 3.997; tick();
  near(audio.volume, .375);
  audio.currentTime = 3.999; tick();
  near(audio.volume, .125);
  audio.currentTime = 4; tick();
  assert.equal(audio.volume, 0);
  assert.deepEqual(results, ['end']);
  assert.equal(audio.paused, true);
});

test('fallback full capture fades at its natural boundaries', () => {
  const { api, audios, tick } = setup({ noContext: true });
  api.play('/recorded.wav', .5);
  const audio = audios[0];
  audio.emit('loadedmetadata');
  assert.equal(audio.volume, 0);
  audio.currentTime = .002; tick();
  assert.equal(audio.volume, .25);
  audio.currentTime = 9.998; tick();
  near(audio.volume, .25);
  audio.currentTime = 10; tick();
  assert.equal(audio.volume, 0);
});

test('synchronous playback startup errors clean up the audio graph and propagate', () => {
  const { api, nodes, results, timers } = setup({ playThrows: true });
  assert.throws(() => api.play('/bad.wav', 1.75, { startSeconds: 2, endSeconds: 4 },
    () => results.push('end'), () => results.push('error')), /cannot start/);
  assert.equal(nodes[0].disconnected, true);
  assert.equal(nodes[1].disconnected, true);
  assert.equal(nodes[2].disconnected, true);
  assert.equal(timers.size, 0);
  assert.deepEqual(results, []);
});

test('boost uses a gain and limiter, while ordinary volume and stop retain their behavior', () => {
  const { api, audios, nodes, ac, results } = setup();
  api.play('/quiet.wav', 1.75, null, () => results.push('end'), () => results.push('error'));
  assert.equal(audios[0].volume, 1);
  assert.equal(nodes[1].gain.value, 1.75);
  assert.equal(nodes[2].threshold.value, -1);
  assert.equal(nodes[2].ratio.value, 20);
  assert.equal(nodes[2].to, ac.destination);
  assert.equal(ac.state, 'running');
  const ordinary = api.play('/loud.wav', .25, null);
  assert.equal(audios[1].volume, 1);
  assert.equal(nodes[4].gain.value, .25);
  ordinary.stop();
  assert.equal(audios[1].paused, true);
});

test('ordinary autoplay falls back to media volume while a suspended context still unlocks for boosted playback', () => {
  const { api, audios, nodes, ac, tick } = setup({ suspended: true });
  api.play('/ordinary.wav', .5, { startSeconds: 2, endSeconds: 4 });
  assert.equal(nodes.length, 0);
  assert.equal(ac.state, 'suspended');
  const audio = audios[0];
  audio.emit('loadedmetadata');
  assert.equal(audio.volume, 0);
  audio.currentTime = 2.002; tick();
  near(audio.volume, .25);
  api.play('/boosted.wav', 1.75);
  assert.equal(nodes.length, 3);
  assert.equal(ac.state, 'running');
});

test('a manually stopped preview does not report an error, and an invalid selection cannot play', () => {
  const { api, audios, results } = setup();
  const sound = api.play('/sound.wav', 1, null, () => results.push('end'), () => results.push('error'));
  sound.stop();
  assert.deepEqual(results, []);
  api.play('/sound.wav', 1, { startSeconds: 11 }, () => results.push('end'), () => results.push('error'));
  audios[1].emit('loadedmetadata');
  assert.deepEqual(results, ['end']);
});
