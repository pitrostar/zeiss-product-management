import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { chromium, expect } from '@playwright/test';

// Never infer the project, Compose files, credentials or URLs from local development.
const project = 'smoke-' + randomUUID();
const env = {
  ...process.env,
  MSSQL_SA_PASSWORD: randomUUID() + 'Aa1!;$literal="',
  MSSQL_PORT: '0',
  API_PORT: '0',
  FRONTEND_PORT: '0',
  API_ENVIRONMENT: 'Assessment',
};
function compose(args, input) {
  const files = input ? ['-f', '-'] : [];
  return execFileSync(
    'docker',
    ['compose', '--env-file', '/dev/null', '-p', project, '-f', 'compose.yaml', ...files, ...args],
    {
      cwd: new URL('../../', import.meta.url),
      env,
      input,
      encoding: 'utf8',
      stdio: ['pipe', 'pipe', 'inherit'],
    },
  ).trim();
}

function origin(service) {
  const address = compose(['port', service, '8080']);
  assert.match(address, /^127\.0\.0\.1:[1-9]\d*$/);
  return 'http://' + address;
}

async function check(url, status, method = 'GET') {
  const response = await fetch(url, {
    method,
    redirect: 'error',
    signal: AbortSignal.timeout(25000),
  });
  assert.equal(response.status, status, url);
  return response;
}

const up = ['up', '-d', '--wait', '--wait-timeout', '180'];
try {
  compose([...up, '--build']);
  const web = origin('frontend');
  const api = origin('api');
  await check(api + '/health', 200);
  await check(api + '/ready', 200);
  await check(api + '/swagger/index.html', 200);
  await check(api + '/openapi/v1.json', 200);
  const products = web + '/api/products';
  const seeds = await (await check(products, 200)).json();
  assert.equal(seeds.length, 8);
  console.log('Healthy, migrated and seeded');

  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    await page.goto(web + '/products');
    const names = page.locator('tbody th button');
    await expect(names).toHaveCount(8);
    await page.getByRole('searchbox').fill('Optical');
    await expect(names).toHaveText([
      'Precision Optical Lens',
      'Optical Calibration Kit',
      'Optical Cleaning Kit',
    ]);
    await page.getByRole('searchbox').clear();
    await page.getByRole('button', { name: /New Product/ }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Name').fill(project);
    await dialog.getByLabel('Price').fill('12.34');
    await dialog.getByLabel('Initial stock').fill('3');
    await dialog.getByRole('button', { name: 'Create product' }).click();
    await expect(page.getByRole('button', { name: project, exact: true })).toBeVisible();
  } finally {
    await browser.close();
  }

  const deleted = '/' + seeds[0].id;
  await check(products + deleted, 204, 'DELETE');
  const missing = await check(products + deleted, 404);
  assert.equal(missing.headers.get('cache-control'), 'no-store');
  assert.match(missing.headers.get('content-type'), /application\/problem\+json/);
  assert.equal((await missing.json()).status, 404);
  const before = await (await check(products, 200)).json();
  assert.equal(before.length, 8);
  assert.equal(before.find((p) => p.name === project).stock, 3);
  console.log('Chromium search, creation, deletion and proxied Problem Details passed');

  compose(['stop', 'sqlserver']);
  await check(api + '/health', 200);
  await check(api + '/ready', 503);
  compose(['down']);
  env.API_ENVIRONMENT = 'Production';
  compose(up);
  await check(origin('api') + '/swagger/index.html', 404);
  const after = await check(origin('frontend') + '/api/products', 200);
  assert.deepEqual(await after.json(), before);
  console.log('Outage probes, persistence, no reseeding and Production Swagger exclusion passed');

  compose(['down']);
  const failure = JSON.stringify({
    services: { 'database-migration': { environment: { ComposeSql__Password: randomUUID() } } },
  });
  assert.throws(() => compose(up, failure));
  const state = (service) => JSON.parse(compose(['ps', '-a', '--format', 'json', service]));
  assert.equal(state('sqlserver').Health, 'healthy');
  assert.equal(state('database-migration').State, 'exited');
  assert.equal(state('database-migration').ExitCode, 1);
  assert.equal(state('api').State, 'created');
  console.log('Expected migration failure blocked API startup');
} catch (error) {
  console.error(compose(['ps', '-a', '--format', '{{.Service}} {{.Status}}']));
  throw error;
} finally {
  compose(['down', '--volumes', '--rmi', 'local']);
}
