import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source = readFileSync(new URL('../../../src/StreamStudio.Overlay/wwwroot/overlay-renderer.js', import.meta.url), 'utf8');
const playbackSource = readFileSync(new URL('../../../src/StreamStudio.Overlay/wwwroot/sound-playback.js', import.meta.url), 'utf8');

function setup(play = () => Promise.resolve(), shared = false) {
  const sounds = [];
  const results = [];
  const element = () => ({ classList: { add() {} }, style: {}, appendChild() {}, textContent: '', clientWidth: 1920, clientHeight: 1080 });
  class Audio {
    constructor(src) { this.events = {}; if (src !== undefined) { this.src = src; } sounds.push(this); }
    addEventListener(name, fn) { this.events[name] = fn; }
    play() { return play(); }
    pause() {}
  }
  const sandbox = { Audio, document: { createElement: element }, window: { addEventListener() {}, setInterval() { return 1; } } };
  if (shared) vm.runInNewContext(playbackSource, sandbox);
  vm.runInNewContext(source, sandbox);
  const renderer = sandbox.window.StreamStudioOverlay.create(element(), { audio: true, soundFinished: (id, ok) => results.push([id, ok]) });
  return { renderer, sounds, results, sandbox };
}

const message = { type: 'sound', playId: 'reward', mediaId: 'sound.mp3', confirm: true };

test('only the end of playback confirms success', () => {
  const { renderer, sounds, results } = setup();
  renderer.handleMessage(message);
  assert.deepEqual(results, []);
  sounds[0].onended();
  sounds[0].onerror();
  assert.deepEqual(results, [['reward', true]]);
});

test('an error, rejected play, or stop reports failure once', async () => {
  const error = setup();
  error.renderer.handleMessage(message);
  error.sounds[0].onerror();
  error.sounds[0].onended();
  assert.deepEqual(error.results, [['reward', false]]);

  const rejected = setup(() => Promise.reject(new Error('blocked')));
  rejected.renderer.handleMessage(message);
  await Promise.resolve();
  assert.deepEqual(rejected.results, [['reward', false]]);

  const stopped = setup();
  stopped.renderer.handleMessage(message);
  stopped.renderer.handleMessage({ type: 'stopSounds' });
  stopped.sounds[0].onended();
  assert.deepEqual(stopped.results, [['reward', false]]);
});

test('a sound displaced by the audio limit reports failure', () => {
  const { renderer, results } = setup();
  renderer.handleMessage(message);
  for (let i = 0; i < 16; i++) renderer.handleMessage({ type: 'sound', playId: `other-${i}`, mediaId: 'other.mp3' });
  assert.deepEqual(results, [['reward', false]]);
});

test('play ids are only names: one like __proto__ plays and stops like any other', () => {
  const { renderer, results } = setup();
  for (const playId of ['__proto__', 'constructor']) renderer.handleMessage({ ...message, playId });
  renderer.handleMessage({ type: 'stopSounds' });
  assert.deepEqual(results, [['__proto__', false], ['constructor', false]]);
});

test('the shared player forwards trim and keeps confirmation when explicitly stopped', () => {
  const { renderer, sounds, results } = setup(undefined, true);
  renderer.handleMessage({ ...message, trim: { startSeconds: 2, endSeconds: 4 } });
  assert.equal(sounds[0].src, '/media/sound.mp3');
  assert.equal(sounds[0].crossOrigin, 'anonymous');
  assert.equal(sounds[0].currentTime, 2);
  renderer.handleMessage({ type: 'stopSounds' });
  assert.deepEqual(results, [['reward', false]]);
  sounds[0].events.ended();
  assert.deepEqual(results, [['reward', false]]);
});

test('a shared player startup exception reports failure and frees its audio slot', () => {
  let fails = true;
  const { renderer, results } = setup(() => {
    if (fails) throw new Error('cannot start');
    return Promise.resolve();
  }, true);
  for (let i = 0; i < 16; i++) renderer.handleMessage({ ...message, playId: `failed-${i}` });
  assert.deepEqual(results, Array.from({ length: 16 }, (_, i) => [`failed-${i}`, false]));

  fails = false;
  for (let i = 0; i < 17; i++) renderer.handleMessage({ ...message, playId: `live-${i}` });
  assert.deepEqual(results[16], ['live-0', false]);
  assert.equal(results.length, 17);
  renderer.handleMessage({ type: 'stopSounds' });
  assert.equal(results.length, 33);
});

test('synchronous shared playback completion does not leave a stale handle', () => {
  const { renderer, results, sandbox } = setup();
  let stops = 0;
  sandbox.window.StreamStudioSound = {
    play(url, volume, trim, onEnd) { onEnd(); return { stop() { stops++; } }; },
  };
  renderer.handleMessage(message);
  renderer.handleMessage({ type: 'stopSounds' });
  assert.deepEqual(results, [['reward', true]]);
  assert.equal(stops, 0);
});

test('a shared player returning no handle reports failure and leaves no entry to stop', () => {
  const { renderer, results, sandbox } = setup();
  sandbox.window.StreamStudioSound = { play() { return null; } };
  renderer.handleMessage(message);
  renderer.handleMessage({ type: 'stopSounds' });
  assert.deepEqual(results, [['reward', false]]);
});

test('a shared startup exception reports once even when a stop follows', () => {
  const { renderer, results, sandbox } = setup();
  sandbox.window.StreamStudioSound = { play() { throw new Error('cannot start'); } };
  renderer.handleMessage(message);
  renderer.handleMessage({ type: 'stopSounds' });
  assert.deepEqual(results, [['reward', false]]);
});
