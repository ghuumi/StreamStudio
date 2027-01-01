export function syncIndeterminate(filter) {
    if (!filter) return;
    for (const checkbox of filter.querySelectorAll('input[data-indeterminate]')) {
        checkbox.indeterminate = checkbox.dataset.indeterminate === 'true';
    }
}
