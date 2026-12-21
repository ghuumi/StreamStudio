import test from 'node:test';
import assert from 'node:assert/strict';
import { playPreviewSound, stopPreviewSounds } from '../../../src/StreamStudio.Overlay/wwwroot/overlay-interop.js';

// The app's own sound preview (PreviewAudioPlayer.razor) plays through playPreviewSound; Audio is faked here.
const played = [];
globalThis.Audio = class {
  constructor(src) { this.volume = 1; this.paused = false; if (src !== undefined) { this.src = src; } played.push(this); }
  set src(value) { this.url = value; this.corsAtSrc = this.crossOrigin; }
  get src() { return this.url; }
  play() { return Promise.resolve(); }
  pause() { this.paused = true; }
};

test('a sound plays from the preview address with its volume kept in range', () => {
  played.length = 0;
  playPreviewSound({ type: 'sound', mediaId: 'a b', volume: 5, playId: 'p1' }, 'http://x/m/');
  playPreviewSound(JSON.stringify({ type: 'sound', mediaId: 'c', volume: -1, playId: 'p2' }), 'http://x/m/');

  assert.equal(played[0].src, 'http://x/m/a%20b');
  assert.equal(played[0].volume, 1);
  assert.equal(played[1].volume, 0);
  stopPreviewSounds();
});

test('boosted app previews enable anonymous CORS before assigning the virtual host source', () => {
  played.length = 0;
  playPreviewSound({ type: 'sound', mediaId: 'a b', volume: 1.75, playId: 'boost' }, 'https://streamstudio-media.example/');

  assert.equal(played[0].src, 'https://streamstudio-media.example/a%20b');
  assert.equal(played[0].crossOrigin, 'anonymous');
  assert.equal(played[0].corsAtSrc, 'anonymous');
  stopPreviewSounds();
});

test('app sound and editor previews share the selected boundaries', () => {
  played.length = 0;
  const trim = { startSeconds: 2, endSeconds: 4 };
  playPreviewSound({ type: 'sound', mediaId: 'sound', playId: 'trimmed', trim }, '/m/');
  assert.equal(played[0].src, '/m/sound');
  assert.equal(played[0].currentTime, 2);
  const target = { invokeMethodAsync: () => Promise.resolve() };
  globalThis.StreamStudioSound.previewEditor(4, '/editor.wav', 1, trim, target);
  assert.equal(played[1].src, '/editor.wav');
  assert.equal(played[1].currentTime, 2);
  stopPreviewSounds();
});

test('stop all and a skipped alert silence only what they should', () => {
  played.length = 0;
  playPreviewSound({ type: 'sound', mediaId: 'one', playId: 'a' }, '/m/');
  playPreviewSound({ type: 'sound', mediaId: 'two', playId: 'b' }, '/m/');
  playPreviewSound({ type: 'alertEnd', id: 'a', stopSound: true }, '/m/');
  assert.equal(played[0].paused, true);
  assert.equal(played[1].paused, false);

  playPreviewSound({ type: 'stopSounds' }, '/m/');
  assert.equal(played[1].paused, true);
});

test('messages that are not sounds are ignored', () => {
  played.length = 0;
  playPreviewSound({ type: 'sound' }, '/m/');
  playPreviewSound({ type: 'scene' }, '/m/');
  assert.equal(played.length, 0);
});

test('stopPreviewSounds also stops editor previews and reports normal completion', () => {
  played.length = 0;
  const callbacks = [];
  const target = { invokeMethodAsync: method => { callbacks.push(method); return Promise.resolve(); } };

  globalThis.StreamStudioSound.previewEditor(1, '/preview.wav', 1, { startSeconds: 0, endSeconds: 2 }, target);
  stopPreviewSounds();
  stopPreviewSounds();

  assert.equal(played[0].paused, true);
  assert.deepEqual(callbacks, ['EditorPreviewEnded']);
});

test('editor preview completion is reported when playback ends synchronously', () => {
  played.length = 0;
  const callbacks = [];
  const target = { invokeMethodAsync: method => { callbacks.push(method); return Promise.resolve(); } };
  const previousAudio = globalThis.Audio;
  globalThis.Audio = class {
    constructor() { this.readyState = 1; this.duration = 1; this.volume = 1; this.playCount = 0; played.push(this); }
    addEventListener() {}
    play() { this.playCount++; return Promise.resolve(); }
    pause() {}
  };

  try {
    globalThis.StreamStudioSound.previewEditor(2, '/preview.wav', 1, { startSeconds: 2, endSeconds: 3 }, target);
    assert.deepEqual(callbacks, ['EditorPreviewEnded']);
    assert.equal(played[0].playCount, 0);
  } finally {
    globalThis.Audio = previousAudio;
  }
});

test('a synchronous preview start failure propagates without leaving a stale editor entry', () => {
  const callbacks = [];
  const target = { invokeMethodAsync: method => { callbacks.push(method); return Promise.resolve(); } };
  const previousAudio = globalThis.Audio;
  globalThis.Audio = class { constructor() { throw new Error('audio construction failed'); } };

  try {
    assert.throws(
      () => globalThis.StreamStudioSound.previewEditor(3, '/preview.wav', 1, { startSeconds: 0, endSeconds: 2 }, target),
      /audio construction failed/,
    );
    globalThis.StreamStudioSound.stopAllEditorSounds();
    assert.deepEqual(callbacks, []);
  } finally {
    globalThis.Audio = previousAudio;
  }
});
