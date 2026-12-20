import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source = readFileSync(new URL('../../../src/StreamStudio.Overlay/wwwroot/sound-playback.js', import.meta.url), 'utf8');

function setup() {
  const audios = [], nodes = [], timers = new Map(), results = [];
  let next = 0;
  class Audio {
    constructor(url) { this.volume = 1; this.currentTime = 0; this.duration = 10; this.readyState = 0; this.events = {}; this.assignments = []; if (url !== undefined) { this.src = url; } audios.push(this); }
    set crossOrigin(value) { this.assignments.push(['crossOrigin', value]); this.cors = value; }
    get crossOrigin() { return this.cors; }
    set src(value) { this.assignments.push(['src', value]); this.url = value; }
    get src() { return this.url; }
    addEventListener(name, fn) { this.events[name] = fn; }
    play() { return Promise.resolve(); }
    pause() { this.paused = true; }
    emit(name) { this.events[name]?.(); }
  }
  const ac = {
    state: 'suspended', resume() { this.state = 'running'; return Promise.resolve(); },
    createMediaElementSource(audio) { const node = { audio, connect(value) { node.to = value; }, disconnect() {} }; nodes.push(node); return node; },
    createGain() { const node = { gain: {}, connect(value) { node.to = value; }, disconnect() {} }; nodes.push(node); return node; },
    createDynamicsCompressor() { const node = { threshold: {}, knee: {}, ratio: {}, attack: {}, release: {}, connect(value) { node.to = value; }, disconnect() {} }; nodes.push(node); return node; },
    destination: {},
  };
  const sandbox = { Audio, window: { AudioContext: function () { return ac; } }, document: { addEventListener() {} },
    setInterval(fn) { const id = ++next; timers.set(id, fn); return id; }, clearInterval(id) { timers.delete(id); } };
  vm.runInNewContext(source, sandbox);
  const api = sandbox.window.StreamStudioSound;
  const tick = () => { for (const fn of timers.values()) fn(); };
  return { api, audios, nodes, results, tick, ac };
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
  const { api, audios, nodes } = setup();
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
  assert.equal(nodes.length, 6);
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

test('a manually stopped preview does not report an error, and an invalid selection cannot play', () => {
  const { api, audios, results } = setup();
  const sound = api.play('/sound.wav', 1, null, () => results.push('end'), () => results.push('error'));
  sound.stop();
  assert.deepEqual(results, []);
  api.play('/sound.wav', 1, { startSeconds: 11 }, () => results.push('end'), () => results.push('error'));
  audios[1].emit('loadedmetadata');
  assert.deepEqual(results, ['end']);
});
