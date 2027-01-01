import test from 'node:test';
import assert from 'node:assert/strict';
import { syncIndeterminate } from '../../../src/StreamStudio.App/wwwroot/js/sound-tag-filter.js';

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
