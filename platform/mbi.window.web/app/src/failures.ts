import { post } from './host';

// Imported before every other module: what fails while they load is told too. An error that React meets while it draws comes here by itself.
window.addEventListener('error', (event) => {
  post('failed', { text: event.message, at: `${event.filename}:${event.lineno}:${event.colno}` });
});
window.addEventListener('unhandledrejection', (event) => {
  // The reason's message when it has one, and the reason itself as text when it has none.
  const reason: unknown = event.reason;
  const message = typeof reason === 'object' && reason !== null && 'message' in reason ? reason.message : undefined;
  post('failed', { text: typeof message === 'string' ? message : String(reason), at: '' });
});
