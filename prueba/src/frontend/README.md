# NorthgateUi

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 19.2.27.

## Development server

To start a local development server, run:

```bash
ng serve
```

Once the server is running, open your browser and navigate to `http://localhost:4200/`. The application will automatically reload whenever you modify any of the source files.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Karma](https://karma-runner.github.io) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

For end-to-end (e2e) testing, run:

# Northgate Cover Frontend

Angular single-page app for creating quotes and managing policy search, history, endorsements, and cancellations.

## Run locally

Start the API first from `prueba/src/backend/Northgate.Api`:

```bash
dotnet run --launch-profile http
```

Then, from this directory:

```bash
npm install
npm start
```

Open `http://localhost:4200`. The development server forwards `/api` to the API at `http://localhost:5080` using `proxy.conf.json`.

## Build and tests

```bash
npm run build
npm test -- --watch=false --browsers=ChromeHeadless
```

The unit tests cover the app shell and quote start-date validation. The API remains the source of truth for rating and business rules.
