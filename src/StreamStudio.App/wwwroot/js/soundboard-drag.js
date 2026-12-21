// Pointer-driven Soundboard dragging: lifts a visual copy, follows the pointer across the app, and settles or returns it.
const DRAG_START_PX = 4;
const EDGE_SCROLL_PX = 56;
const MAX_SCROLL_SPEED = 20;
const SETTLE_MS = 190;
const TARGET_SCALE = 0.9;

let nextId = 1;
const instances = new Map();
const byRoot = new WeakMap();

export function attach(root, dotNet) {
  if (!root) return 0;
  const old = byRoot.get(root);
  if (old) detach(old);

  const id = nextId++;
  const state = {
    id,
    root,
    dotNet,
    document: root.ownerDocument,
    scroll: root.closest('.app-body') ?? root.ownerDocument.scrollingElement,
    pending: null,
    drag: null,
    target: null,
    raf: 0,
    suppressClick: null,
  };

  state.pointerDown = event => onPointerDown(state, event);
  state.pointerMove = event => onPointerMove(state, event);
  state.pointerUp = event => onPointerUp(state, event);
  state.pointerCancel = event => cancelPointer(state, event);
  state.keyDown = event => onKeyDown(state, event);
  state.dragStart = event => onNativeDragStart(state, event);
  state.click = event => onClick(state, event);
  state.blur = () => cancel(state);

  root.addEventListener('pointerdown', state.pointerDown, true);
  root.addEventListener('dragstart', state.dragStart, true);
  state.document.addEventListener('pointermove', state.pointerMove, { capture: true, passive: false });
  state.document.addEventListener('pointerup', state.pointerUp, true);
  state.document.addEventListener('pointercancel', state.pointerCancel, true);
  state.document.addEventListener('keydown', state.keyDown, true);
  state.document.addEventListener('click', state.click, true);
  state.document.defaultView?.addEventListener('blur', state.blur);
  instances.set(id, state);
  byRoot.set(root, id);
  return id;
}

export function detach(idOrRoot) {
  const id = typeof idOrRoot === 'number' ? idOrRoot : byRoot.get(idOrRoot);
  const state = id ? instances.get(id) : null;
  if (!state) return;

  finishImmediately(state);
  state.root.removeEventListener('pointerdown', state.pointerDown, true);
  state.root.removeEventListener('dragstart', state.dragStart, true);
  state.document.removeEventListener('pointermove', state.pointerMove, true);
  state.document.removeEventListener('pointerup', state.pointerUp, true);
  state.document.removeEventListener('pointercancel', state.pointerCancel, true);
  state.document.removeEventListener('keydown', state.keyDown, true);
  state.document.removeEventListener('click', state.click, true);
  state.document.defaultView?.removeEventListener('blur', state.blur);
  byRoot.delete(state.root);
  instances.delete(state.id);
}

/** Maps a pointer target to the same move operation as the Razor drop handlers. */
export function destinationFor(source, target) {
  if (!source || !target || target.dropBoard !== source.boardId) return null;
  const mode = source.kind === 'sound' ? target.soundDrop : target.groupDrop;
  if (mode !== 'inside' && mode !== 'before') return null;

  if (source.kind === 'sound') {
    return {
      kind: 'sound',
      mode,
      boardId: source.boardId,
      itemId: source.id,
      groupId: optionalId(target.soundGroup),
      beforeId: optionalId(target.soundBefore),
    };
  }

  if (source.kind === 'group') {
    return {
      kind: 'group',
      mode,
      boardId: source.boardId,
      itemId: source.id,
      parentId: optionalId(target.groupParent),
      beforeId: optionalId(target.groupBefore),
    };
  }

  return null;
}

function onPointerDown(state, event) {
  if (event.button !== 0 || event.isPrimary === false || state.pending || state.drag) return;
  const element = event.target?.closest ? event.target : event.target?.parentElement;
  if (!element) return;
  const source = element.closest('[data-drag-kind]');
  if (!source || !state.root.contains(source)) return;
  if (!source.dataset.dragKind || !source.dataset.dragId || !source.dataset.dragBoard) return;
  const control = element.closest('button, a, input, select, textarea, [contenteditable="true"]');
  if (control && !control.classList.contains('sound-tile')) return;

  const nativeDraggable = typeof source.draggable === 'boolean' ? source.draggable : null;
  if (nativeDraggable !== null) source.draggable = false;
  state.pending = {
    pointerId: event.pointerId,
    source,
    kind: source.dataset.dragKind,
    id: source.dataset.dragId,
    boardId: source.dataset.dragBoard,
    startX: event.clientX,
    startY: event.clientY,
    x: event.clientX,
    y: event.clientY,
    rect: source.getBoundingClientRect(),
    nativeDraggable,
  };
}

function onPointerMove(state, event) {
  const pending = state.pending;
  const drag = state.drag;
  if (pending && event.pointerId !== pending.pointerId) return;
  if (drag && event.pointerId !== drag.pointerId) return;
  if (!pending && !drag) return;

  if (pending) {
    pending.x = event.clientX;
    pending.y = event.clientY;
    if (Math.hypot(event.clientX - pending.startX, event.clientY - pending.startY) < DRAG_START_PX) return;
    begin(state, pending, event);
  }

  const current = state.drag;
  if (!current) return;
  event.preventDefault();
  current.previousX = current.x;
  current.previousY = current.y;
  current.x = event.clientX;
  current.y = event.clientY;
  scheduleFrame(state);
}

function begin(state, pending, event) {
  const preview = makePreview(pending.source, pending.kind);
  const rect = pending.rect;
  preview.style.left = `${rect.left}px`;
  preview.style.top = `${rect.top}px`;
  preview.style.width = `${rect.width}px`;
  preview.style.height = `${rect.height}px`;
  preview.style.transform = 'translate3d(0, 0, 0) scale(1.025)';

  const layer = state.root.closest('.app-shell') ?? state.document.body;
  layer.append(preview);

  const originGroup = pending.kind === 'group' ? pending.source.closest('.sound-group') : null;
  pending.source.classList.add('soundboard-drag-origin');
  if (originGroup) originGroup.classList.add('is-dragged');
  state.root.classList.add(pending.kind === 'sound' ? 'is-sound-dragging' : 'is-group-dragging');
  state.document.body.classList.add('soundboard-drag-active');
  state.oldBodyCursor = state.document.body.style.cursor;
  state.document.body.style.cursor = 'grabbing';

  try { pending.source.setPointerCapture(event.pointerId); } catch { }
  state.pending = null;
  state.drag = {
    ...pending,
    preview,
    originGroup,
    x: event.clientX,
    y: event.clientY,
    previousX: event.clientX,
    previousY: event.clientY,
    ending: false,
  };
  state.suppressClick = { kind: pending.kind, id: pending.id, until: Number.POSITIVE_INFINITY };
  scheduleFrame(state);
}

function onPointerUp(state, event) {
  if (!state.drag) {
    if (state.pending?.pointerId === event.pointerId) clearPending(state);
    return;
  }

  if (event.pointerId !== state.drag.pointerId || state.drag.ending) return;
  state.drag.x = event.clientX;
  state.drag.y = event.clientY;
  state.drag.ending = true;
  const target = targetAt(state);
  finish(state, target);
}

function cancelPointer(state, event) {
  if (state.drag && event.pointerId === state.drag.pointerId) cancel(state);
  else if (state.pending?.pointerId === event.pointerId) clearPending(state);
}

function onKeyDown(state, event) {
  if (event.key === 'Escape' && (state.drag || state.pending)) {
    event.preventDefault();
    event.stopImmediatePropagation();
    cancel(state);
  }
}

function onNativeDragStart(state, event) {
  if (!state.pending && !state.drag) return;
  event.preventDefault();
  event.stopImmediatePropagation();
}

function onClick(state, event) {
  if (!state.suppressClick || event.detail === 0 || performance.now() > state.suppressClick.until) return;
  const source = event.target?.closest?.('[data-drag-kind]');
  if (!source || source.dataset.dragKind !== state.suppressClick.kind || source.dataset.dragId !== state.suppressClick.id) return;
  event.preventDefault();
  event.stopImmediatePropagation();
}

async function finish(state, found) {
  const drag = state.drag;
  if (!drag) return;
  stopFrame(state);
  clearTarget(state);
  try { drag.source.releasePointerCapture(drag.pointerId); } catch { }

  let accepted = false;
  const targetRect = found?.element.getBoundingClientRect();
  if (found && state.dotNet) {
    try {
      if (found.destination.kind === 'sound') {
        accepted = await state.dotNet.invokeMethodAsync(
          'DropSoundFromJs',
          found.destination.boardId,
          found.destination.itemId,
          found.destination.groupId,
          found.destination.beforeId);
      } else {
        accepted = await state.dotNet.invokeMethodAsync(
          'DropGroupFromJs',
          found.destination.boardId,
          found.destination.itemId,
          found.destination.parentId,
          found.destination.beforeId);
      }
    } catch (error) {
      console.warn("The soundboard couldn't finish this drag.", error);
      accepted = false;
    }
  }

  if (!instances.has(state.id) || state.drag !== drag) return;
  const origin = findSource(state.root, drag.kind, drag.id)?.getBoundingClientRect() ?? drag.rect;
  await settle(state, accepted ? targetRect ?? origin : origin, accepted);
  state.suppressClick = { kind: drag.kind, id: drag.id, until: performance.now() + 420 };
  clearDrag(state);
}

function cancel(state) {
  clearPending(state);
  if (!state.drag || state.drag.ending) return;
  state.drag.ending = true;
  const drag = state.drag;
  try { drag.source.releasePointerCapture(drag.pointerId); } catch { }
  stopFrame(state);
  clearTarget(state);
  const origin = drag.source.isConnected ? drag.source.getBoundingClientRect() : drag.rect;
  settle(state, origin, false).then(() => {
    if (state.drag === drag) {
      state.suppressClick = { kind: drag.kind, id: drag.id, until: performance.now() + 420 };
      clearDrag(state);
    }
  });
}

async function settle(state, destination, accepted) {
  const drag = state.drag;
  if (!drag) return;
  const preview = drag.preview;
  const dx = destination.left + (accepted ? (destination.width - drag.rect.width) / 2 : 0) - drag.rect.left;
  const dy = destination.top + (accepted ? (destination.height - drag.rect.height) / 2 : 0) - drag.rect.top;
  const transform = `translate3d(${dx}px, ${dy}px, 0) rotate(0deg) scale(${accepted ? TARGET_SCALE : 1})`;
  const duration = state.document.defaultView?.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 1 : accepted ? SETTLE_MS * 0.8 : SETTLE_MS;
  preview.classList.remove('soundboard-preview-over-target');
  if (!preview.animate || duration <= 1) {
    preview.style.transform = transform;
    preview.style.opacity = accepted ? '0' : '1';
    return;
  }

  try {
    await preview.animate(
      [
        { transform: preview.style.transform || getCurrentTransform(state, drag), opacity: 1 },
        { transform, opacity: accepted ? 0 : 1 },
      ],
      { duration, easing: 'cubic-bezier(0.16, 1, 0.3, 1)', fill: 'forwards' }).finished;
  } catch {
  }
}

function scheduleFrame(state) {
  if (state.raf || !state.drag) return;
  const request = state.document.defaultView?.requestAnimationFrame;
  if (!request) {
    paint(state);
    return;
  }
  state.raf = request.call(state.document.defaultView, () => {
    state.raf = 0;
    paint(state);
  });
}

function paint(state) {
  const drag = state.drag;
  if (!drag || drag.ending) return;
  state.root.classList.add(drag.kind === 'sound' ? 'is-sound-dragging' : 'is-group-dragging');
  const dx = drag.x - drag.startX;
  const dy = drag.y - drag.startY;
  const velocity = clamp((drag.x - drag.previousX) * 0.45, -2.5, 2.5);
  drag.preview.style.transform = `translate3d(${dx}px, ${dy}px, 0) rotate(${velocity}deg) scale(1.025)`;
  autoScroll(state, drag);
  updateTarget(state);
  scheduleFrame(state);
}

function updateTarget(state) {
  const found = targetAt(state);
  if (found?.element === state.target?.element) {
    if (found) found.element.classList.add(found.destination.mode === 'before' ? 'soundboard-drop-before' : 'soundboard-drop-inside');
    return;
  }
  clearTarget(state);
  if (!found) return;
  state.target = found;
  found.element.classList.add(found.destination.mode === 'before' ? 'soundboard-drop-before' : 'soundboard-drop-inside');
  state.drag.preview.classList.add('soundboard-preview-over-target');
}

function targetAt(state) {
  const drag = state.drag;
  if (!drag) return null;
  const hit = state.document.elementFromPoint?.(drag.x, drag.y);
  const element = hit?.closest?.('[data-drop-board]');
  if (!element || !state.root.contains(element)) return null;
  if (drag.kind === 'sound' && (element === drag.source || drag.source.contains(element))) return null;
  if (drag.kind === 'group' && drag.originGroup?.contains(element)) return null;
  const destination = destinationFor(drag, element.dataset);
  return destination ? { element, destination } : null;
}

function autoScroll(state, drag) {
  const scroll = state.scroll;
  if (!scroll) return;
  const rect = scroll.getBoundingClientRect();
  const top = rect.top + EDGE_SCROLL_PX;
  const bottom = rect.bottom - EDGE_SCROLL_PX;
  let speed = 0;
  if (drag.y < top) speed = -MAX_SCROLL_SPEED * clamp((top - drag.y) / EDGE_SCROLL_PX, 0, 1);
  else if (drag.y > bottom) speed = MAX_SCROLL_SPEED * clamp((drag.y - bottom) / EDGE_SCROLL_PX, 0, 1);
  if (!speed) return;
  const before = scroll.scrollTop;
  scroll.scrollTop += speed;
  if (scroll.scrollTop !== before) updateTarget(state);
}

function clearTarget(state) {
  const target = state.target?.element;
  if (target) {
    target.classList.remove('soundboard-drop-before', 'soundboard-drop-inside');
  }
  state.drag?.preview.classList.remove('soundboard-preview-over-target');
  state.target = null;
}

function clearDrag(state) {
  const drag = state.drag;
  if (!drag) return;
  restoreDraggable(drag);
  drag.preview.remove();
  drag.source.classList.remove('soundboard-drag-origin');
  drag.originGroup?.classList.remove('is-dragged');
  state.root.classList.remove('is-sound-dragging', 'is-group-dragging');
  state.document.body.classList.remove('soundboard-drag-active');
  state.document.body.style.cursor = state.oldBodyCursor ?? '';
  state.oldBodyCursor = null;
  state.drag = null;
  state.pending = null;
  state.target = null;
}

function finishImmediately(state) {
  stopFrame(state);
  clearTarget(state);
  clearDrag(state);
  clearPending(state);
}

function stopFrame(state) {
  if (!state.raf) return;
  state.document.defaultView?.cancelAnimationFrame?.(state.raf);
  state.raf = 0;
}

function makePreview(source, kind) {
  const preview = source.cloneNode(true);
  preview.classList.remove('is-dragged', 'soundboard-drag-origin');
  preview.classList.add(
    'soundboard-drag-preview',
    kind === 'group' ? 'soundboard-group-preview' : 'soundboard-sound-preview');
  preview.removeAttribute('id');
  preview.removeAttribute('data-item-id');
  preview.removeAttribute('draggable');
  preview.setAttribute('aria-hidden', 'true');
  preview.setAttribute('tabindex', '-1');
  preview.setAttribute('inert', '');
  preview.querySelectorAll?.('[id]').forEach(element => element.removeAttribute('id'));
  preview.querySelectorAll?.('button, input, select, textarea').forEach(element => {
    element.setAttribute('disabled', '');
    element.setAttribute('tabindex', '-1');
  });
  return preview;
}

function findSource(root, kind, id) {
  return [...root.querySelectorAll('[data-drag-kind]')].find(source =>
    source.dataset.dragKind === kind && source.dataset.dragId === id) ?? null;
}

function getCurrentTransform(state, drag) {
  const dx = drag.x - drag.startX;
  const dy = drag.y - drag.startY;
  return `translate3d(${dx}px, ${dy}px, 0) rotate(0deg) scale(1.025)`;
}

function optionalId(value) {
  return value ? value : null;
}

function clamp(value, minimum, maximum) {
  return Math.max(minimum, Math.min(maximum, value));
}

function clearPending(state) {
  restoreDraggable(state.pending);
  state.pending = null;
}

function restoreDraggable(drag) {
  if (drag?.nativeDraggable !== null && typeof drag?.nativeDraggable === 'boolean' && drag.source) {
    drag.source.draggable = drag.nativeDraggable;
  }
}
