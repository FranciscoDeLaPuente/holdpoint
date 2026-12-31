// Limpieza común tras cada prueba: desmonta lo renderizado y restaura fetch.
import { cleanup } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

// jsdom no implementa showModal() ni close() de <dialog>: se imitan con lo que usa el panel.
// Como en el navegador, showModal() abre, pone el foco en el primer control y `Esc` emite `cancel` y cierra.
const openDialogs: HTMLDialogElement[] = [];
const escapeListeners = new WeakMap<HTMLDialogElement, (event: KeyboardEvent) => void>();

HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
  if (this.open) return;
  this.setAttribute('open', '');
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key !== 'Escape' || event.defaultPrevented || !this.isConnected) return;
    // Solo responde el diálogo de encima, el último abierto.
    if (openDialogs.filter((dialog) => dialog.isConnected).at(-1) !== this) return;
    event.preventDefault();
    if (this.dispatchEvent(new Event('cancel', { cancelable: true }))) this.close();
  };
  openDialogs.push(this);
  escapeListeners.set(this, onKeyDown);
  this.ownerDocument.addEventListener('keydown', onKeyDown);
  const focusable = 'button:not([disabled]), [href], input:not([disabled]), [tabindex]';
  (this.querySelector<HTMLElement>('[autofocus]') ?? this.querySelector<HTMLElement>(focusable))?.focus();
};

HTMLDialogElement.prototype.close = function (this: HTMLDialogElement) {
  if (!this.open) return;
  this.removeAttribute('open');
  // Cerrar uno que no está en la pila (abierto sin showModal) no quita ningún otro.
  const index = openDialogs.indexOf(this);
  if (index >= 0) openDialogs.splice(index, 1);
  const onKeyDown = escapeListeners.get(this);
  if (onKeyDown) this.ownerDocument.removeEventListener('keydown', onKeyDown);
  this.dispatchEvent(new Event('close'));
};
