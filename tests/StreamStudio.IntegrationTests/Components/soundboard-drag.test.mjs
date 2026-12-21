// Pointer and payload tests for the Soundboard's floating drag interaction.
import test from 'node:test';
import assert from 'node:assert/strict';
import { attach, detach, destinationFor } from '../../../src/StreamStudio.App/wwwroot/js/soundboard-drag.js';

test('a sound target becomes the existing move payload', () => {
  const source = { kind: 'sound', id: 'sound-1', boardId: 'board-1' };

  assert.deepEqual(destinationFor(source, {
    dropBoard: 'board-1',
    soundDrop: 'before',
    soundGroup: 'group-1',
    soundBefore: 'sound-2',
  }), {
    kind: 'sound',
    mode: 'before',
    boardId: 'board-1',
    itemId: 'sound-1',
    groupId: 'group-1',
    beforeId: 'sound-2',
  });

  assert.deepEqual(destinationFor(source, {
    dropBoard: 'board-1',
    soundDrop: 'inside',
    soundGroup: '',
  }), {
    kind: 'sound',
    mode: 'inside',
    boardId: 'board-1',
    itemId: 'sound-1',
    groupId: null,
    beforeId: null,
  });
});

test('a group target becomes an order or nesting payload', () => {
  const source = { kind: 'group', id: 'group-1', boardId: 'board-1' };

  assert.deepEqual(destinationFor(source, {
    dropBoard: 'board-1',
    groupDrop: 'before',
    groupParent: '',
    groupBefore: 'group-2',
  }), {
    kind: 'group',
    mode: 'before',
    boardId: 'board-1',
    itemId: 'group-1',
    parentId: null,
    beforeId: 'group-2',
  });

  assert.deepEqual(destinationFor(source, {
    dropBoard: 'board-1',
    groupDrop: 'inside',
    groupParent: 'parent-1',
  }), {
    kind: 'group',
    mode: 'inside',
    boardId: 'board-1',
    itemId: 'group-1',
    parentId: 'parent-1',
    beforeId: null,
  });
});

test('targets for another board or drag kind are not accepted', () => {
  const source = { kind: 'sound', id: 'sound-1', boardId: 'board-1' };

  assert.equal(destinationFor(source, { dropBoard: 'board-2', soundDrop: 'inside' }), null);
  assert.equal(destinationFor(source, { dropBoard: 'board-1', groupDrop: 'inside' }), null);
  assert.equal(destinationFor({ ...source, kind: 'unknown' }, { dropBoard: 'board-1', groupDrop: 'inside' }), null);
});

test('a lifted sound follows the pointer and settles on an accepted target', async () => {
  const fixture = fixtureWith('sound');
  const calls = [];
  const id = attach(fixture.root, {
    invokeMethodAsync(method, ...args) {
      calls.push([method, ...args]);
      return Promise.resolve(true);
    },
  });

  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointermove', pointer(130, 120, 'move'));
  fixture.view.tick();

  const preview = fixture.app.children.find(element => element.classList.contains('soundboard-drag-preview'));
  assert.ok(preview, 'a copy is lifted out of the sound grid');
  assert.match(preview.style.transform, /translate3d\(30px, 20px/);
  assert.ok(fixture.source.classList.contains('soundboard-drag-origin'));

  fixture.document.hit = fixture.target;
  fixture.view.tick();
  assert.ok(fixture.target.classList.contains('soundboard-drop-inside'));
  assert.ok(preview.classList.contains('soundboard-preview-over-target'));

  fixture.document.fire('pointerup', pointer(130, 120, 'up'));
  await nextTurn();

  assert.deepEqual(calls, [['DropSoundFromJs', 'board-1', 'sound-1', 'group-1', null]]);
  assert.equal(fixture.animations.length, 1);
  assert.equal(fixture.app.children.includes(preview), false, 'the settled copy is removed');
  assert.equal(fixture.source.classList.contains('soundboard-drag-origin'), false);
  detach(id);
});

test('letting go away from a target animates the sound back to its origin', async () => {
  const fixture = fixtureWith('sound');
  const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });

  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointermove', pointer(130, 120, 'move'));
  fixture.view.tick();
  fixture.document.fire('pointerup', pointer(130, 120, 'up'));
  await nextTurn();

  const frames = fixture.animations[0];
  assert.ok(frames);
  assert.match(frames.at(-1).transform, /translate3d\(0px, 0px/);
  assert.equal(frames.at(-1).opacity, 1);
  assert.equal(fixture.app.children.some(element => element.classList.contains('soundboard-drag-preview')), false);
  detach(id);
});

for (const kind of ['sound', 'group']) {
  test(`Escape prevents a ${kind} drop while the return animation is running`, async () => {
    const fixture = fixtureWith(kind);
    let finishAnimation;
    fixture.document.animationFinished = new Promise(resolve => { finishAnimation = resolve; });
    const calls = [];
    const id = attach(fixture.root, {
      invokeMethodAsync(...args) {
        calls.push(args);
        return Promise.resolve(true);
      },
    });

    pointerDown(fixture.source, fixture.root);
    fixture.document.fire('pointermove', pointer(130, 120, 'move'));
    fixture.document.hit = fixture.target;
    fixture.document.fire('keydown', { key: 'Escape', preventDefault() { }, stopImmediatePropagation() { } });
    fixture.document.fire('pointerup', pointer(130, 120, 'up'));

    assert.deepEqual(calls, []);
    assert.equal(fixture.animations.length, 1);
    finishAnimation();
    await nextTurn();
    assert.equal(fixture.app.children.some(element => element.classList.contains('soundboard-drag-preview')), false);
    detach(id);
  });

  test(`a cancelled ${kind} release is suppressed even after the return animation`, async t => {
    const fixture = fixtureWith(kind);
    let now = 0;
    t.mock.method(performance, 'now', () => now);
    const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });

    pointerDown(fixture.source, fixture.root);
    fixture.document.fire('pointermove', pointer(130, 120, 'move'));
    fixture.document.fire('keydown', { key: 'Escape', preventDefault() { }, stopImmediatePropagation() { } });
    await nextTurn();
    now = 10000;
    fixture.document.fire('pointerup', pointer(100, 100, 'up'));

    const releaseClick = click(fixture.source);
    fixture.document.fire('click', releaseClick);
    assert.equal(releaseClick.prevented, true);
    assert.equal(releaseClick.stopped, true);
    detach(id);
  });

  for (const canceled of [false, true]) {
    test(`a new ${kind} click during ${canceled ? 'cancellation' : 'settlement'} remains usable`, async () => {
      const fixture = fixtureWith(kind);
      let finishAnimation;
      fixture.document.animationFinished = new Promise(resolve => { finishAnimation = resolve; });
      const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });

      pointerDown(fixture.source, fixture.root);
      fixture.document.fire('pointermove', pointer(130, 120, 'move'));
      if (canceled) {
        fixture.document.fire('keydown', { key: 'Escape', preventDefault() { }, stopImmediatePropagation() { } });
      } else {
        fixture.document.fire('pointerup', pointer(130, 120, 'up'));
      }

      pointerDown(fixture.source, fixture.root);
      finishAnimation();
      await nextTurn();
      fixture.document.fire('pointerup', pointer(100, 100, 'up'));
      const freshClick = click(fixture.source);
      fixture.document.fire('click', freshClick);
      assert.equal(freshClick.prevented, false);
      assert.equal(freshClick.stopped, false);
      detach(id);
    });
  }

  test(`a new ${kind} click after settlement is not suppressed`, async () => {
    const fixture = fixtureWith(kind);
    const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });

    pointerDown(fixture.source, fixture.root);
    fixture.document.fire('pointermove', pointer(130, 120, 'move'));
    fixture.document.fire('pointerup', pointer(130, 120, 'up'));
    await nextTurn();

    pointerDown(fixture.source, fixture.root);
    fixture.document.fire('pointerup', pointer(100, 100, 'up'));
    const freshClick = click(fixture.source);
    fixture.document.fire('click', freshClick);
    assert.equal(freshClick.prevented, false);
    detach(id);
  });
}

test('drag release clicks are suppressed without blocking keyboard clicks or later pointer clicks', async () => {
  const fixture = fixtureWith('sound');
  const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });

  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointermove', pointer(130, 120, 'move'));
  fixture.document.fire('pointerup', pointer(130, 120, 'up'));

  const keyboardClick = click(fixture.source, 0);
  fixture.document.fire('click', keyboardClick);
  assert.equal(keyboardClick.prevented, false);
  const otherPointerClick = click(fixture.source, 1, 8);
  fixture.document.fire('click', otherPointerClick);
  assert.equal(otherPointerClick.prevented, false);
  const releaseClick = click(fixture.source);
  fixture.document.fire('click', releaseClick);
  assert.equal(releaseClick.prevented, true);
  await nextTurn();
  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointerup', pointer(100, 100, 'up'));
  const freshClick = click(fixture.source);
  fixture.document.fire('click', freshClick);
  assert.equal(freshClick.prevented, false);
  detach(id);
});

test('a late drop callback does not suppress a new gesture', async () => {
  const fixture = fixtureWith('sound');
  let finishDrop;
  const id = attach(fixture.root, {
    invokeMethodAsync: () => new Promise(resolve => { finishDrop = resolve; }),
  });

  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointermove', pointer(130, 120, 'move'));
  fixture.document.hit = fixture.target;
  fixture.document.fire('pointerup', pointer(130, 120, 'up'));
  pointerDown(fixture.source, fixture.root);
  finishDrop(true);
  await nextTurn();

  const freshClick = click(fixture.source);
  fixture.document.fire('click', freshClick);
  assert.equal(freshClick.prevented, false);
  detach(id);
});

test('a primary pointerdown outside the soundboard clears stale suppression', async () => {
  const fixture = fixtureWith('sound');
  const id = attach(fixture.root, { invokeMethodAsync: () => Promise.resolve(true) });
  pointerDown(fixture.source, fixture.root);
  fixture.document.fire('pointermove', pointer(130, 120, 'move'));
  fixture.document.fire('pointerup', pointer(130, 120, 'up'));
  await nextTurn();

  fixture.document.fire('pointerdown', pointer(0, 0, 'down', fixture.body));
  const laterClick = click(fixture.source);
  fixture.document.fire('click', laterClick);
  assert.equal(laterClick.prevented, false);
  detach(id);
});

function fixtureWith(kind) {
  const view = new FakeView();
  const app = new FakeElement(['app-shell']);
  const body = new FakeElement(['body']);
  const document = new FakeDocument(view, body);
  const root = new FakeElement(['soundboard-page'], document);
  root.parentElement = app;
  app.append(root);
  body.append(app);

  const source = new FakeElement(['sound-tile-wrap'], document);
  source.dataset = { dragKind: kind, dragId: 'sound-1', dragBoard: 'board-1' };
  source.rect = { left: 100, top: 100, width: 160, height: 140 };
  source.parentElement = root;
  root.append(source);

  const target = new FakeElement(['sound-group'], document);
  target.dataset = {
    dropBoard: 'board-1',
    soundDrop: 'inside',
    soundGroup: 'group-1',
    groupDrop: 'inside',
    groupParent: 'group-1',
  };
  target.rect = { left: 500, top: 240, width: 800, height: 220 };
  target.parentElement = root;
  root.append(target);
  root.dropChildren = [source, target];

  return { view, app, body, document, root, source, target, animations: document.animations };
}

function pointerDown(source, root) {
  root.ownerDocument.fire('pointerdown', pointer(100, 100, 'down', source));
}

function pointer(clientX, clientY, phase, target = null) {
  return {
    button: 0,
    buttons: phase === 'up' ? 0 : 1,
    clientX,
    clientY,
    detail: 1,
    isPrimary: true,
    pointerId: 7,
    target,
    preventDefault() { },
    stopImmediatePropagation() { },
    stopPropagation() { },
  };
}

function click(target, detail = 1, pointerId = 7) {
  return {
    target,
    detail,
    pointerId,
    prevented: false,
    stopped: false,
    preventDefault() { this.prevented = true; },
    stopImmediatePropagation() { this.stopped = true; },
  };
}

function nextTurn() {
  return new Promise(resolve => setTimeout(resolve, 0));
}

class FakeClassList {
  constructor(values = []) {
    this.values = new Set(values);
  }

  add(...values) { values.forEach(value => this.values.add(value)); }
  remove(...values) { values.forEach(value => this.values.delete(value)); }
  contains(value) { return this.values.has(value); }
}

class FakeElement {
  constructor(classes = [], ownerDocument = null) {
    this.classList = new FakeClassList(classes);
    this.ownerDocument = ownerDocument;
    this.parentElement = null;
    this.children = [];
    this.dataset = {};
    this.style = {};
    this.rect = { left: 0, top: 0, width: 0, height: 0 };
    this.listeners = new Map();
    this.dropChildren = [];
    this.isConnected = true;
  }

  addEventListener(type, listener) {
    const current = this.listeners.get(type) ?? [];
    current.push(listener);
    this.listeners.set(type, current);
  }

  removeEventListener(type, listener) {
    this.listeners.set(type, (this.listeners.get(type) ?? []).filter(item => item !== listener));
  }

  fire(type, event) {
    for (const listener of this.listeners.get(type) ?? []) listener(event);
  }

  append(child) {
    child.parentElement = this;
    this.children.push(child);
    return child;
  }

  remove() {
    if (!this.parentElement) return;
    this.parentElement.children = this.parentElement.children.filter(child => child !== this);
    this.parentElement = null;
    this.isConnected = false;
  }

  contains(element) {
    return element === this || this.children.includes(element) || this.dropChildren.includes(element);
  }

  closest(selector) {
    if (selector === '[data-drag-kind]' && this.dataset.dragKind) return this;
    if (selector === '[data-drop-board]' && this.dataset.dropBoard) return this;
    if (selector === '.app-shell' && this.classList.contains('app-shell')) return this;
    if (selector === '.sound-group' && this.classList.contains('sound-group')) return this;
    if (selector === 'button, a, input, select, textarea, [contenteditable="true"]') return null;
    return this.parentElement?.closest(selector) ?? null;
  }

  cloneNode() {
    const clone = new FakeElement([...this.classList.values], this.ownerDocument);
    clone.dataset = { ...this.dataset };
    clone.rect = { ...this.rect };
    clone.animate = (frames) => {
      this.ownerDocument.animations.push(frames);
      return { finished: this.ownerDocument.animationFinished ?? Promise.resolve() };
    };
    return clone;
  }

  querySelectorAll(selector) {
    if (selector === '[data-drag-kind]') return this.dropChildren.filter(element => element.dataset.dragKind);
    return [];
  }

  getBoundingClientRect() { return { ...this.rect }; }
  setPointerCapture() { }
  releasePointerCapture() { }
  setAttribute() { }
  removeAttribute() { }
}

class FakeDocument {
  constructor(view, body) {
    this.defaultView = view;
    this.body = body;
    this.body.style = {};
    this.listeners = new Map();
    this.animations = [];
    this.hit = null;
    body.ownerDocument = this;
    view.document = this;
  }

  addEventListener(type, listener) {
    const current = this.listeners.get(type) ?? [];
    current.push(listener);
    this.listeners.set(type, current);
  }

  removeEventListener(type, listener) {
    this.listeners.set(type, (this.listeners.get(type) ?? []).filter(item => item !== listener));
  }

  fire(type, event) {
    for (const listener of this.listeners.get(type) ?? []) listener(event);
  }

  elementFromPoint() { return this.hit; }
  get scrollingElement() { return this.body; }
}

class FakeView {
  constructor() {
    this.frames = [];
    this.listeners = new Map();
  }

  addEventListener(type, listener) { this.listeners.set(type, listener); }
  removeEventListener(type, listener) { if (this.listeners.get(type) === listener) this.listeners.delete(type); }
  requestAnimationFrame(callback) {
    this.frames.push(callback);
    return this.frames.length;
  }

  cancelAnimationFrame(id) {
    this.frames[id - 1] = null;
  }

  matchMedia() { return { matches: false }; }

  tick() {
    const callback = this.frames.find(item => typeof item === 'function');
    if (callback) {
      this.frames[this.frames.indexOf(callback)] = null;
      callback(16);
    }
  }
}
