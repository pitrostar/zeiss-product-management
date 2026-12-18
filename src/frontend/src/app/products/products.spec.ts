import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ProductApiService } from './product-api.service';
import { ProductsStore } from './products.store';
import { Inventory } from './inventory';

const url = '/api/products';
const item = url + '/100000';
const details = { name: 'Lens', description: null, price: '9999999999999999.99' };
const version = '/////AAAAAE=';
const product = {
  ...details,
  id: 100000,
  stock: 2,
  version,
  createdAtUtc: '2026-01-01T00:00:00Z',
  updatedAtUtc: null,
};
function wire(stock = 2) {
  return JSON.stringify({ ...product, stock }).replace(
    JSON.stringify(details.price),
    details.price,
  );
}
let http: HttpTestingController;
let api: ProductApiService;
beforeEach(() => {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting(), ProductsStore],
  });
  http = TestBed.inject(HttpTestingController);
  api = TestBed.inject(ProductApiService);
});
afterEach(() => http.verify());

describe('ProductApiService', () => {
  it('decodes exact prices and native integers on both read shapes', async () => {
    const list = firstValueFrom(api.list());
    http.expectOne({ method: 'GET', url }).flush('[' + wire() + ']');
    expect(await list).toEqual([product]);
    const result = firstValueFrom(api.get(100000));
    http.expectOne({ method: 'GET', url: item }).flush(wire());
    expect(await result).toEqual(product);
  });
  it('encodes literal names and includes zero bounds', async () => {
    const search = firstValueFrom(api.search('A&B +'));
    http.expectOne(url + '/search?name=A%26B%20%2B').flush('[]');
    expect(await search).toEqual([]);
    const range = firstValueFrom(api.stockLevel(0, 0));
    http.expectOne(url + '/stock-level?min=0&max=0').flush('[]');
    expect(await range).toEqual([]);
  });
  it('posts numeric EUR without rounding and retains Location', async () => {
    const result = firstValueFrom(api.create({ ...details, stock: 0 }));
    const req = http.expectOne({ method: 'POST', url });
    expect(req.request.headers.get('Content-Type')).toBe('application/json');
    expect(req.request.body).toBe(
      '{"name":"Lens","description":null,"price":9999999999999999.99,"stock":0}',
    );
    req.flush(wire(0), { status: 201, statusText: 'Created', headers: { Location: item } });
    const response = await result;
    expect(response.status).toBe(201);
    expect(response.headers.get('Location')).toBe(item);
    expect(response.body?.price).toBe(details.price);
  });
  it('copies the opaque version, excludes stock and accepts empty PUT and DELETE responses', async () => {
    const update = firstValueFrom(api.update(100000, { name: 'Lens', price: '1.230', version }));
    const req = http.expectOne({ method: 'PUT', url: item });
    expect(req.request.body).toBe('{"name":"Lens","price":1.230,"version":"/////AAAAAE="}');
    const empty = { status: 204, statusText: 'No Content' };
    req.flush(null, empty);
    await update;
    const deletion = firstValueFrom(api.delete(100000));
    http.expectOne({ method: 'DELETE', url: item }).flush(null, empty);
    await deletion;
  });
  it.each(['1.001', '10000000000000000', '-1', '1e2'])(
    'rejects %s before sending',
    async (price) => {
      await expect(
        firstValueFrom(api.create({ ...details, price, stock: 0 })),
      ).rejects.toMatchObject({ code: 'validation_failed' });
    },
  );
  it.each([
    ['addToStock', 'add-to-stock', 3],
    ['decrementStock', 'decrement-stock', 1],
  ] as const)('returns the %s snapshot', async (method, path, stock) => {
    const result = firstValueFrom(api[method](100000, 1));
    const req = http.expectOne({ method: 'POST', url: item + '/' + path + '/1' });
    expect(req.request.body).toBeNull();
    req.flush(wire(stock));
    expect(await result).toEqual({ ...product, stock });
  });
  it('retains validation fields and trace identifiers from text errors', async () => {
    const result = firstValueFrom(api.list());
    const problem = {
      title: 'Invalid',
      status: 400,
      code: 'validation_failed',
      traceId: 'abc',
      errors: { name: ['Required'] },
    };
    http.expectOne(url).flush(JSON.stringify(problem), { status: 400, statusText: 'Bad Request' });
    await expect(result).rejects.toEqual(problem);
  });
});

describe('ProductsStore', () => {
  let store: ProductsStore;
  beforeEach(() => {
    store = TestBed.inject(ProductsStore);
  });
  it('cancels stale searches and intersects inclusive bounds with server matches', () => {
    store.search('L');
    const old = http.expectOne(url + '/search?name=L');
    store.search('Le');
    expect(old.cancelled).toBe(true);
    const current = http.expectOne(url + '/search?name=Le');
    store.filterStock({ min: 1, max: 2 });
    expect(current.cancelled).toBe(true);
    expect(store.loading()).toBe(true);
    http.expectOne(url + '/search?name=Le').flush('[' + [0, 1, 2, 3].map(wire).join(',') + ']');
    expect(store.products().map((p) => p.stock)).toEqual([1, 2]);
    expect(store.loading()).toBe(false);
    store.search('');
    http.expectOne(url + '/stock-level?min=1&max=2').flush('[]');
    expect(store.products()).toEqual([]);
  });
  it('refreshes current results and selection once after a successful write', () => {
    store.search('Lens');
    const path = url + '/search?name=Lens';
    http.expectOne(path).flush('[' + wire() + ']');
    store.select(100000);
    store.addToStock(100000, 1);
    store.addToStock(100000, 1);
    expect(store.mutating()).toBe(true);
    expect(store.selectedProduct()?.stock).toBe(2);
    http.expectOne(item + '/add-to-stock/1').flush(wire(3));
    expect(store.mutating()).toBe(false);
    expect(store.loading()).toBe(true);
    http.expectOne(path).flush('[' + wire(3) + ']');
    expect(store.selectedProduct()?.stock).toBe(3);
    store.delete(100000);
    http.expectOne(item).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne(path).flush('[]');
    expect(store.selectedProduct()).toBeNull();
  });
  it('does not replay a lost stock response or trigger a success refresh', () => {
    store.decrementStock(100000, 1);
    http.expectOne(item + '/decrement-stock/1').error(new ProgressEvent('error'));
    expect(store.error()?.status).toBe(0);
    expect(store.mutating()).toBe(false);
  });
  it('recovers after a conflict on explicit refresh', () => {
    store.update(100000, { ...details, version });
    http
      .expectOne(item)
      .flush(
        { title: 'Conflict', code: 'concurrency_conflict' },
        { status: 409, statusText: 'Conflict' },
      );
    expect(store.error()?.code).toBe('concurrency_conflict');
    store.refresh();
    http.expectOne(url).flush('[]');
    expect(store.error()).toBeNull();
  });
});

it('renders loading, failure, empty and populated inventory on refresh', () => {
  const fixture = TestBed.createComponent(Inventory);
  const root: HTMLElement = fixture.nativeElement;
  fixture.detectChanges();
  expect(root.textContent).toContain('Loading');
  http.expectOne(url).flush('Unavailable', { status: 503, statusText: 'Unavailable' });
  fixture.detectChanges();
  expect(root.querySelector('[role=alert]')).toBeTruthy();
  root.querySelector('button')!.click();
  http.expectOne(url).flush('[]');
  fixture.detectChanges();
  expect(root.textContent).toContain('No products');
  root.querySelector('button')!.click();
  http.expectOne(url).flush('[' + wire() + ']');
  fixture.detectChanges();
  expect(root.textContent).toContain(details.price);
});
