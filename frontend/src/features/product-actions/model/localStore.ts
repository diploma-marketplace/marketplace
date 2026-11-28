export const COMPARE_LIMIT = 4;

let snapshot: readonly number[] = [];
const listeners = new Set<() => void>();

export const localStore = {
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  },

  getSnapshot: () => snapshot,

  toggle(id: number): boolean {
    const has = snapshot.includes(id);
    if (!has && snapshot.length >= COMPARE_LIMIT) return false;

    snapshot = has ? snapshot.filter((item) => item !== id) : [...snapshot, id];
    listeners.forEach((listener) => listener());
    return true;
  },
};