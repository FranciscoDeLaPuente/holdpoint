// Limpieza común tras cada prueba: desmonta lo renderizado y restaura fetch.
import { cleanup } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

// jsdom no implementa showModal() ni close() de <dialog>: se imitan con lo que usa el panel.
// Como en el navegador, showModal() abre, pone el foco en el primer control y `Esc` emite `cancel` y cierra.
const escapeListeners = new WeakMap<HTMLDialogElement, (event: KeyboardEvent) => void>();

HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
  if (this.open) return;
  this.setAttribute('open', '');
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key !== 'Escape' || event.defaultPrevented || !this.isConnected) return;
    if (this.dispatchEvent(new Event('cancel', { cancelable: true }))) this.close();
  };
  escapeListeners.set(this, onKeyDown);
  this.ownerDocument.addEventListener('keydown', onKeyDown);
  const focusable = 'button:not([disabled]), [href], input:not([disabled]), [tabindex]';
  (this.querySelector<HTMLElement>('[autofocus]') ?? this.querySelector<HTMLElement>(focusable))?.focus();
};

HTMLDialogElement.prototype.close = function (this: HTMLDialogElement) {
  if (!this.open) return;
  this.removeAttribute('open');
  const onKeyDown = escapeListeners.get(this);
  if (onKeyDown) this.ownerDocument.removeEventListener('keydown', onKeyDown);
  this.dispatchEvent(new Event('close'));
};
