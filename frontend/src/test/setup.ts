import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';
import { resetCsrfToken } from '../api/client';
import i18n from '../i18n';

// Leaflet needs a real browser layout engine; tests replace the map with a stub.
vi.mock('../components/map/StoreMap', () => ({ default: () => null }));

beforeEach(async () => {
  localStorage.clear();
  resetCsrfToken();
  await i18n.changeLanguage('de');
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});
