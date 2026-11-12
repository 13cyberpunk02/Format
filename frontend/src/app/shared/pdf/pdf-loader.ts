import type { PDFDocumentProxy } from 'pdfjs-dist';

/** Файлы pdf.js (обработчик, шрифты, таблицы символов) лежат рядом с приложением - см. assets в angular.json. */
const PDFJS_BASE = '/pdfjs/';

export const POINTS_PER_MM = 72 / 25.4;

let library: Promise<typeof import('pdfjs-dist')> | null = null;

/** pdf.js весит больше остального приложения - подгружаем только при первом открытии просмотра. */
function loadLibrary(): Promise<typeof import('pdfjs-dist')> {
  library ??= import('pdfjs-dist').then((pdfjs) => {
    pdfjs.GlobalWorkerOptions.workerSrc = `${PDFJS_BASE}pdf.worker.min.mjs`;
    return pdfjs;
  });
  return library;
}

/** Открыть PDF из памяти браузера. Документ после использования нужно закрыть: document.loadingTask.destroy(). */
export async function openPdf(blob: Blob): Promise<PDFDocumentProxy> {
  const pdfjs = await loadLibrary();

  return pdfjs.getDocument({
    data: new Uint8Array(await blob.arrayBuffer()),
    cMapUrl: `${PDFJS_BASE}cmaps/`,
    cMapPacked: true,
    standardFontDataUrl: `${PDFJS_BASE}standard_fonts/`,
    wasmUrl: `${PDFJS_BASE}wasm/`,
    iccUrl: `${PDFJS_BASE}iccs/`,
  }).promise;
}

/** Отмена отрисовки - не ошибка: пользователь просто сменил масштаб или лист. */
export function isRenderCancelled(error: unknown): boolean {
  return error instanceof Error && error.name === 'RenderingCancelledException';
}

export function isPasswordError(error: unknown): boolean {
  return error instanceof Error && error.name === 'PasswordException';
}
