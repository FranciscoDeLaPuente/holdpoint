// Formato de datos en el idioma de la interfaz. Aparte de index.ts, que solo tiene t().

/**
 * Fecha y hora como «27 nov 2026, 10:42», en la zona horaria del navegador.
 * @param iso - Instante en ISO 8601.
 * @returns La fecha formateada.
 */
export function formatDateTime(iso: string): string {
  return new Date(iso).toLocaleString('es-ES', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}
