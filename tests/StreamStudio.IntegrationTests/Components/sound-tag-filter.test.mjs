import test from 'node:test';
import assert from 'node:assert/strict';
import { detach, sync, syncIndeterminate } from '../../../src/StreamStudio.App/wwwroot/js/sound-tag-filter.js';

test('group checkboxes reflect partial selection on every render, scoped to the filter', () => {
  const partial = { dataset: { indeterminate: 'true' }, indeterminate: false };
  const full = { dataset: { indeterminate: 'false' }, indeterminate: true };
  const otherFilter = { indeterminate: true };
  const filter = {
    querySelectorAll(selector) {
      assert.equal(selector, 'input[data-indeterminate]');
      return [partial, full];
    },
  };

  syncIndeterminate(filter);
  assert.equal(partial.indeterminate, true);
  assert.equal(full.indeterminate, false);
  assert.equal(otherFilter.indeterminate, true);

  partial.dataset.indeterminate = 'false';
  full.dataset.indeterminate = 'true';
  syncIndeterminate(filter);
  assert.equal(partial.indeterminate, false);
  assert.equal(full.indeterminate, true);
  assert.doesNotThrow(() => syncIndeterminate(null));
});

test('filter stays inside the scroll area and follows resize, scroll and group expansion', () => {
  const listeners = new Map();
  const oldWindow = globalThis.window;
  globalThis.window = {
    innerWidth: 1280, innerHeight: 800,
    addEventListener(type, handler) { listeners.set(type, handler); },
    removeEventListener(type, handler) { if (listeners.get(type) === handler) listeners.delete(type); },
  };
  let open = false;
  let toggle;
  let anchor = { left: 282, right: 316, top: 730, bottom: 764 };
  const menu = {
    style: {},
    matches() { return open; },
    showPopover() { open = true; },
    hidePopover() { open = false; },
    getBoundingClientRect() { return { width: 310, height: 220 }; },
  };
  const body = {
    clientLeft: 0, clientTop: 0, clientWidth: 1000, clientHeight: 700,
    getBoundingClientRect() { return { left: 280, top: 40 }; },
  };
  const filter = {
    open: false,
    querySelector(selector) { return selector === '.sound-tag-filter-menu' ? menu : null; },
    querySelectorAll() { return []; },
    closest() { return body; },
    getBoundingClientRect() { return anchor; },
    addEventListener(type, handler) { if (type === 'toggle') toggle = handler; },
    removeEventListener(type, handler) { if (type === 'toggle' && toggle === handler) toggle = undefined; },
  };
  try {
    sync(filter);
    assert.equal(open, false);
    filter.open = true;
    toggle({ target: filter });
    assert.equal(open, true);
    assert.equal(menu.style.left, '288px');
    assert.equal(menu.style.top, '506px');
    assert.equal(menu.style.maxWidth, '984px');
    assert.equal(menu.style.maxHeight, '684px');

    anchor = { left: 1200, right: 1234, top: 100, bottom: 134 };
    listeners.get('resize')();
    assert.equal(menu.style.left, '924px');
    assert.equal(menu.style.top, '138px');
    anchor = { left: 300, right: 334, top: 100, bottom: 134 };
    listeners.get('scroll')();
    assert.equal(menu.style.left, '300px');
    toggle({ target: {} });
    assert.equal(menu.style.top, '138px');

    filter.open = false;
    toggle({ target: filter });
    assert.equal(open, false);
    filter.open = true;
    sync(filter);
    assert.equal(open, true);
    detach(filter);
    assert.equal(open, false);
    assert.equal(toggle, undefined);
    assert.equal(listeners.size, 0);
    detach(filter);
  } finally {
    globalThis.window = oldWindow;
  }
});
