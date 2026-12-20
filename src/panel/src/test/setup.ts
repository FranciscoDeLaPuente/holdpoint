// Limpieza común tras cada prueba: desmonta lo renderizado y restaura fetch.
import { cleanup } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});
