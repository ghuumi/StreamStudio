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
    constructor(url) { this.volume = 1; this.currentTime = 0; this.duration = 10; this.readyState = 0; this.events = {}; this.assignments = []; if (url !== undefined) { this.src = url; } audios.push(this); }
    set crossOrigin(value) { this.assignments.push(['crossOrigin', value]); this.cors = value; }
    get crossOrigin() { return this.cors; }
    set src(value) { this.assignments.push(['src', value]); this.url = value; }
    get src() { return this.url; }
    addEventListener(name, fn) { this.events[name] = fn; }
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
    destination: {},
  };
  const sandbox = { Audio, window: options.noContext ? {} : { AudioContext: function () { return ac; } }, document: { addEventListener() {} },
    setInterval(fn) { const id = ++next; timers.set(id, fn); return id; }, clearInterval(id) { timers.delete(id); } };
  vm.runInNewContext(source, sandbox);
  const api = sandbox.window.StreamStudioSound;
  const tick = () => { for (const fn of timers.values()) fn(); };
  return { api, audios, nodes, results, tick, ac, timers };
}

test('trim seeks before playback and stops at the selected end, without rewriting the source', () => {
  const { api, audios, tick, results } = setup();
  api.play('/original.mp3', .5, { startSeconds: 2, endSeconds: 4 }, () => results.push('end'), () => results.push('error'));
  const audio = audios[0];
  assert.equal(audio.src, '/original.mp3');
  assert.equal(audio.volume, .5);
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
  assert.equal(nodes[7].gain.value, 1);
  assert.equal(nodes[7].to, ac.destination);
  assert.equal(nodes.length, 8);
});

test('normal and boosted playback fade selected boundaries in the audio clock without changing the source', () => {
  for (const level of [.5, 1.75]) {
    const { api, audios, nodes, ac } = setup();
    api.play('/original.wav', level, { startSeconds: 2, endSeconds: 4 });
    const audio = audios[0], gain = nodes[1].gain;
    assert.equal(audio.volume, level > 1 ? 1 : level);
    assert.deepEqual(gain.events, [['set', 0, 8]]);
    audio.emit('loadedmetadata');
    audio.emit('playing');
    const base = level > 1 ? level : 1;
    assert.deepEqual(gain.events.slice(1), [
      ['cancel', 8], ['set', 0, 8], ['ramp', base, 8.004],
      ['set', base, 9.996], ['ramp', 0, 10],
    ]);
    assert.equal(nodes[0].audio, audio);
    assert.equal(nodes[1].to, level > 1 ? nodes[2] : ac.destination);
    assert.equal(audio.src, '/original.wav');
    assert.equal(audio.currentTime, 2);
    assert.equal(audio.volume, level > 1 ? 1 : level);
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
  assert.equal(audios[1].volume, .25);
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
