// Runs before setup.ts so i18n's language detector sees a working localStorage.
/**
 * Node 25+ ships its own experimental `localStorage` global. Without a
 * --localstorage-file it is unusable and shadows jsdom's implementation.
 * vite.config.ts disables it; this in-memory fallback covers any Node
 * version where that flag is unavailable.
 */
function installMemoryStorage() {
  if (typeof globalThis.localStorage?.clear === 'function') return;
  const store = new Map<string, string>();
  const storage: Storage = {
    get length() {
      return store.size;
    },
    clear: () => store.clear(),
    getItem: (key) => store.get(key) ?? null,
    key: (index) => [...store.keys()][index] ?? null,
    removeItem: (key) => void store.delete(key),
    setItem: (key, value) => void store.set(key, String(value)),
  };
  Object.defineProperty(globalThis, 'localStorage', { value: storage, configurable: true, writable: true });
}

installMemoryStorage();

export {};
