# Format: frontend

[Русский](README.md) · **English**

The web app of the drawing-print service. For the service itself, the layout rules and running it on a
server, see the [root README](../README.en.md).

Angular 22 (standalone components, signals), Taiga UI 5 (components, dark theme, Lucide icons),
Tailwind CSS 4 for layout, pdf.js for viewing drawings, Vitest for tests. The user interface is in Russian and English.

## Running for development

You need Node.js 22. The `auth`, `storage` and `print` services must be running locally; how to start them
is described in the root README, section «Development».

```sh
npm install
npm start      # http://localhost:4200
```

The dev server forwards `/api` requests to the services according to `proxy.conf.json`:

| Path | Service | Port |
|---|---|---|
| `/api/auth` | auth | 5169 |
| `/api/drawings` | storage | 5133 |
| `/api/print` | print | 5134 |

## Commands

| Command | What it does |
|---|---|
| `npm start` | Dev server with live reload |
| `npm run build` | Production build into `dist/frontend/browser` |
| `npm test` | Tests (Vitest) |
| `npx prettier --write src` | Formatting per `.prettierrc` |

## Screens

| Path | Screen | For |
|---|---|---|
| `/login` | Sign-in | everyone |
| `/` | Home: printer status, monthly summary | employees |
| `/new` | New job: upload, library, sheet print size, roll layout, sending | employees |
| `/orders`, `/orders/:id` | My jobs and job details | employees |
| `/queue` | Shared print queue, read-only | employees |
| `/profile` | Profile and password change | employees |
| `/admin/queue` | Print-room queue with retry of failed jobs | administrators |
| `/admin/orders` | All orders | administrators |
| `/admin/users` | Users | administrators |

Routes are in `src/app/app.routes.ts`. Each screen is lazy-loaded on first navigation.

## Structure

```
src/app/
  core/          app-wide singletons
    api/         service requests and response types (models.ts)
    auth/        sign-in, token, request interceptor, route guards
  features/      screens, one folder per section
  layout/        shell: side menu, header, shared dialogs
  shared/        shared functions and components
    pdf/         pdf.js loading
    ui/          modal, drawing viewer, print rules, small widgets
public/          favicon, theme selection script that runs before the app loads
nginx/           nginx configuration for the production image
```

## How things work

**Sign-in and session.** The access token lives in memory, not in browser storage. The session is extended
by a cookie: on start the app tries to restore it, and the `auth.interceptor.ts` interceptor refreshes the
token once on a 401 response and repeats the request. So a 401 from `/api/auth/refresh` before sign-in
is expected, not an error.

**Data.** Reads go through `httpResource`, actions through classes in `core/api`. The user-facing error
message is extracted by `problemMessage` from `core/api/problem.ts`.

**Theme.** Colours are variables in `src/styles.css` for the dark and light themes, wired into Tailwind in
the `@theme` block. Templates use only these names (`bg-surf-2`, `text-ink-5`, `text-warn`), never
arbitrary colours. The theme is chosen in `public/theme-init.js` before the app starts, so the screen
does not flash.

**Language.** Interface texts live in the dictionaries `core/i18n/ru.ts` and `core/i18n/en.ts`. The English
dictionary must mirror the structure of the Russian one, or the build fails. A template takes text from the
`t()` signal: `{{ t().nav.home }}`, with a number - `{{ t().count.sheets(3) }}` (each language has its own
plural rules). The language switches without a reload and is remembered in the browser. Every request to
`/api/` carries an `Accept-Language` header, and the services write errors in that language
(`Lang.T("…", "…")` on the server).

**Icons.** Every icon is first added to the list in `core/icons.ts`; after that it can be used in a template
by name: `<fa-icon icon="eye" />`. An icon not on the list will not show.

**Drawing viewer.** There is one viewer for the whole app, placed in the shell. It opens from anywhere
through the `DrawingViewer` service:

```ts
viewer.showDrawing(drawing);                       // a drawing from storage
viewer.show({ fileName, load, pageNumber, ... });  // any PDF, e.g. a file from the user's disk
```

pdf.js weighs about as much as the rest of the app, so it is loaded only when the viewer is first opened.
Its worker, fonts and character maps are copied into the build from `node_modules/pdfjs-dist`; this is set
up in `angular.json`, `assets` section, and served at `/pdfjs/`.

**Formats.** The format list comes from the server (`FormatsService`). How far a sheet is from a format is
computed by the functions in `shared/format-match.ts`. The UI does not duplicate the layout rules: the print
service computes the layout, the UI only draws the response.

## Build and nginx

The production image is built from the `Dockerfile`: the app build, then nginx without root privileges.
The configuration is `nginx/default.conf`:

- HTTP redirects to HTTPS; the certificate is mounted as a volume from `deploy/certs`.
- `/api/auth`, `/api/drawings`, `/api/print` are proxied to the services.
- Files with a hash in their name are cached for a year, `index.html` is not cached, pdf.js files for an hour.
- A Content Security Policy (CSP) is set.

Two things to keep in mind when changing things:

- **CSP.** Scripts, styles and requests are allowed only from the app's own origin. A new library that loads
  something from a third-party origin or uses `eval` will not work in production, even though it works
  fine on the dev server, which has no CSP. WebAssembly is allowed, as pdf.js needs it.
- **`.mjs` files.** They are not in nginx's default MIME type list, and a browser will not run JavaScript
  served without a type. The type is set separately for `/pdfjs/`; new `.mjs` files elsewhere will need it too.

## Tests

Tests currently cover the sheet-to-format matching functions (`shared/format-match.spec.ts`), the print
size functions (`shared/print-size.spec.ts`), the dictionaries and language switching
(`core/i18n/i18n.spec.ts`) and creation of the root component. New tests go next to the
code, in `*.spec.ts` files.
