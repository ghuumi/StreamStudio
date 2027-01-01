import { position } from './popover-menu.js';

const filters = new WeakMap();
const margin = 8;

export function sync(filter) {
    if (!filter) return;
    syncIndeterminate(filter);
    if (!filters.has(filter)) {
        const menu = filter.querySelector('.sound-tag-filter-menu');
        if (!menu || typeof menu.showPopover !== 'function') return;
        const place = () => placeMenu(filter, menu);
        const toggle = event => {
            if (event.target === filter) {
                if (filter.open) {
                    if (!menu.matches(':popover-open')) menu.showPopover();
                    place();
                } else if (menu.matches(':popover-open')) {
                    menu.hidePopover();
                }
            } else if (event.target !== menu && filter.open) {
                place();
            }
        };
        filter.addEventListener('toggle', toggle, true);
        window.addEventListener('resize', place);
        window.addEventListener('scroll', place, true);
        filters.set(filter, { toggle, place });
    }
    const state = filters.get(filter);
    if (filter.open) state.toggle({ target: filter });
}

export function detach(filter) {
    const state = filters.get(filter);
    if (!state) return;
    filter.removeEventListener('toggle', state.toggle, true);
    window.removeEventListener('resize', state.place);
    window.removeEventListener('scroll', state.place, true);
    const menu = filter.querySelector('.sound-tag-filter-menu');
    if (menu?.matches(':popover-open')) menu.hidePopover();
    filters.delete(filter);
}

function placeMenu(filter, menu) {
    if (!filter.open || !menu.matches(':popover-open')) return;
    const body = filter.closest('.app-body');
    const rect = body?.getBoundingClientRect();
    const left = Math.max(0, rect ? rect.left + body.clientLeft : 0);
    const top = Math.max(0, rect ? rect.top + body.clientTop : 0);
    const right = Math.min(window.innerWidth, rect ? rect.left + body.clientLeft + body.clientWidth : window.innerWidth);
    const bottom = Math.min(window.innerHeight, rect ? rect.top + body.clientTop + body.clientHeight : window.innerHeight);
    const width = Math.max(0, right - left);
    const height = Math.max(0, bottom - top);
    menu.style.maxWidth = `${Math.max(0, width - 2 * margin)}px`;
    menu.style.maxHeight = `${Math.max(0, height - 2 * margin)}px`;
    const anchor = filter.getBoundingClientRect();
    const size = menu.getBoundingClientRect();
    const point = position(
        { left: anchor.left - left, right: anchor.right - left, top: anchor.top - top, bottom: anchor.bottom - top },
        { width: size.width, height: size.height },
        { width, height }, true);
    menu.style.left = `${left + point.left}px`;
    menu.style.top = `${top + point.top}px`;
}

export function syncIndeterminate(filter) {
    if (!filter) return;
    for (const checkbox of filter.querySelectorAll('input[data-indeterminate]')) {
        checkbox.indeterminate = checkbox.dataset.indeterminate === 'true';
    }
}
