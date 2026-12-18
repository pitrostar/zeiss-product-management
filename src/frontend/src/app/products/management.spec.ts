import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { vi } from 'vitest';
import { Inventory } from './inventory';
import { ProductsStore } from './products.store';
import { ProductDialog, Action } from './product-dialog';

const url = '/api/products';
const item = url + '/100000';
const product = {
  name: 'Lens',
  id: 100000,
  stock: 5,
  price: '9999999999999999.99',
  description: null,
  createdAtUtc: '2026-01-01T00:00:00Z',
  updatedAtUtc: null,
  version: 'opaque',
};
const wire = JSON.stringify(product).replace('"' + product.price + '"', product.price);
const conflict = { status: 409, statusText: 'Conflict' };
const empty = { status: 204, statusText: 'No Content' };
let http: HttpTestingController;
beforeEach(() => {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting(), ProductsStore],
  });
  http = TestBed.inject(HttpTestingController);
});
afterEach(() => {
  vi.useRealTimers();
  http.verify();
});
function open(action: Action) {
  const ref = TestBed.inject(MatDialog).open(ProductDialog, {
    data: { action, product: action === 'New Product' ? undefined : product },
  });
  if (action !== 'New Product') http.expectOne({ method: 'GET', url: item }).flush(wire);
  TestBed.tick();
  return ref;
}
it('debounces queries, rejects invalid bounds and keeps full totals after a filtered write', () => {
  vi.useFakeTimers();
  const dashboard = TestBed.createComponent(Inventory).componentInstance;
  http
    .expectOne(url)
    .flush(JSON.stringify([0, 1, 5, 6].map((stock, id) => ({ ...product, stock, id }))));
  expect(dashboard.store.summary()).toEqual({ count: 4, total: 12, low: 2, empty: 1 });
  dashboard.filters.patchValue({ min: '5', max: '4' });
  vi.advanceTimersByTime(310);
  http.expectNone(() => true);
  dashboard.filters.patchValue({ name: 'Lens', max: '5' });
  vi.advanceTimersByTime(299);
  http.expectNone(() => true);
  vi.advanceTimersByTime(1);
  const path = url + '/search?name=Lens';
  http.expectOne(path).flush('[' + wire + ']');
  expect(dashboard.store.summary()?.count).toBe(4);
  dashboard.store.delete(product.id);
  http.expectOne(item).flush(null, empty);
  http.expectOne(path).flush('[]');
  http.expectOne(url).flush('[]');
  expect(dashboard.store.summary()?.count).toBe(0);
  expect(dashboard.filtered()).toBe(true);
});
it('validates trimmed lengths, required values, cents and integer boundaries', () => {
  const d = open('New Product').componentInstance;
  expect(d.form.invalid).toBe(true);
  d.form.patchValue({
    name: ' ' + 'a'.repeat(150),
    price: '1.230',
    description: 'b'.repeat(1000),
    stock: '2147483647',
  });
  expect(d.form.valid).toBe(true);
  for (const name of ['  ', 'x'.repeat(151)]) {
    d.fields.name.setValue(name);
    expect(d.fields.name.invalid).toBe(true);
  }
  d.fields.description.setValue('b'.repeat(1001));
  expect(d.fields.description.invalid).toBe(true);
  for (const stock of ['', '-1', '1.2', '2147483648']) {
    d.fields.stock.setValue(stock);
    expect(d.fields.stock.invalid).toBe(true);
  }
  d.fields.price.setValue('1.001');
  expect(d.fields.price.invalid).toBe(true);
});
it('keeps rejected input and field diagnostics, then submits exact cents once', () => {
  const ref = open('New Product');
  const d = ref.componentInstance;
  const close = vi.spyOn(ref, 'close');
  d.form.patchValue({ name: 'Lens', price: product.price, stock: '0' });
  d.submit();
  d.submit();
  const req = http.expectOne({ method: 'POST', url });
  expect(req.request.body).toContain('"price":' + product.price);
  req.flush(JSON.stringify({ title: 'Invalid', errors: { Name: ['Rejected'] }, traceId: 'abc' }), {
    status: 400,
    statusText: 'Invalid',
  });
  expect(d.fields.name.getError('server')).toBe('Rejected');
  expect(d.message()).toContain('abc');
  expect(close).not.toHaveBeenCalled();
  d.fields.name.setValue('Lens 2');
  d.submit();
  http.expectOne(url).flush(wire, { status: 201, statusText: 'Created' });
  expect(close).toHaveBeenCalledWith('Product created.');
  http.expectOne(url).flush('[]');
});
it('requires comparison and keeps the draft across conflict reload', () => {
  const ref = open('Edit product');
  const d = ref.componentInstance;
  const close = vi.spyOn(ref, 'close');
  d.fields.name.setValue('Draft');
  d.submit();
  http.expectOne(item).flush({ title: 'Conflict', code: 'concurrency_conflict' }, conflict);
  d.submit();
  expect(d.blocked).toBe(true);
  d.reload();
  http.expectOne(item).flush(wire.replace('opaque', 'next').replace('Lens', 'Other'));
  expect(d.fields.name.value).toBe('Draft');
  expect(d.blocked).toBe(true);
  d.reviewed.set(true);
  d.submit();
  const req = http.expectOne({ method: 'PUT', url: item });
  expect(req.request.body).toContain('"version":"next"');
  expect(req.request.body).not.toContain('stock');
  req.flush(null, empty);
  expect(close).toHaveBeenCalledWith('Product updated.');
  http.expectOne(url).flush('[]');
});
it('shows identity and allows cancellation without deleting', () => {
  open('Delete product');
  const dialog = document.querySelector('[role=dialog]')!;
  expect(dialog.textContent).toContain('Lens');
  expect(dialog.textContent).toContain('#100000');
  dialog.querySelector('button')!.click();
  http.expectNone(item);
});
it('deletes only on confirmation and refreshes', () => {
  open('Delete product');
  document.querySelector<HTMLButtonElement>('[role=dialog] button[type=submit]')!.click();
  http.expectOne({ method: 'DELETE', url: item }).flush(null, empty);
  http.expectOne(url).flush('[]');
});
it('handles concurrent deletion', () => {
  const d = open('Delete product').componentInstance;
  d.submit();
  http
    .expectOne(item)
    .flush({ title: 'Gone', code: 'product_not_found' }, { status: 404, statusText: 'Gone' });
  expect(d.missing()).toBe(true);
  expect(d.blocked).toBe(true);
  http.expectOne(url).flush('[]');
});
it.each([
  ['Add Stock', 'add-to-stock', 'stock_overflow', '2147483643'],
  ['Remove Stock', 'decrement-stock', 'insufficient_stock', '6'],
] as const)('checks projections and reloads after %s conflicts', (action, path, code, invalid) => {
  const d = open(action).componentInstance;
  for (const quantity of ['0', '-1', '1.1', '', invalid]) {
    d.fields.quantity.setValue(quantity);
    d.submit();
  }
  http.expectNone(() => true);
  d.fields.quantity.setValue('5');
  d.submit();
  http
    .expectOne(item + '/' + path + '/5')
    .flush(JSON.stringify({ title: 'Conflict', code }), conflict);
  expect(d.reloadRequired()).toBe(true);
  expect(d.fields.quantity.value).toBe('5');
});
it('blocks replay until a fresh balance is read after a lost response', () => {
  const d = open('Add Stock').componentInstance;
  d.fields.quantity.setValue('1');
  d.submit();
  http.expectOne(item + '/add-to-stock/1').error(new ProgressEvent('error'));
  expect(d.message()).toContain('uncertain');
  d.submit();
  http.expectNone(() => true);
  d.reload();
  http.expectOne(item).flush(wire.replace('"stock":5', '"stock":6'));
  expect(d.balance).toBe(7);
  expect(d.blocked).toBe(false);
});
it('shares a single confirmed result and completes, rejecting duplicate writes', () => {
  const store = TestBed.inject(ProductsStore);
  const result = store.delete(product.id);
  const complete = vi.fn(),
    error = vi.fn();
  result.subscribe({ complete });
  result.subscribe({ complete });
  store.delete(product.id).subscribe({ error });
  expect(error).toHaveBeenCalledOnce();
  http.expectOne(item).flush(null, empty);
  expect(complete).toHaveBeenCalledTimes(2);
  http.expectOne(url).flush('[]');
});
it('displays the authoritative balance only after a successful adjustment', () => {
  const ref = open('Remove Stock');
  const close = vi.spyOn(ref, 'close');
  const d = ref.componentInstance;
  d.fields.quantity.setValue('2');
  expect(d.balance).toBe(3);
  d.submit();
  expect(close).not.toHaveBeenCalled();
  http
    .expectOne({ method: 'POST', url: item + '/decrement-stock/2' })
    .flush(wire.replace('"stock":5', '"stock":1'));
  expect(close).toHaveBeenCalledWith('Stock updated. Current balance: 1.');
  http.expectOne(url).flush('[]');
});
it('shows timestamps and exact prices in read-only details', () => {
  open('Product details');
  const dialog = document.querySelector('[role=dialog]')!;
  expect(dialog.textContent).toContain('2026');
  expect(dialog.textContent).toContain('Never');
  expect(dialog.textContent).toContain(product.price);
  expect(dialog.querySelector('button[type=submit]')).toBeNull();
});

it.each([408, 503, 200])(
  'keeps a decrement locked through a failed recovery after HTTP %i',
  (status) => {
    const ref = open('Remove Stock');
    const d = ref.componentInstance;
    d.fields.quantity.setValue('2');
    d.submit();
    expect(ref.disableClose).toBe(true);
    http.expectOne(item + '/decrement-stock/2').flush('{}', { status, statusText: 'Response' });
    expect(ref.disableClose).toBe(false);
    expect(d.message()).toContain('uncertain');
    d.reload();
    http.expectOne(item).flush(null, { status: 503, statusText: 'Unavailable' });
    d.submit();
    expect(d.blocked).toBe(true);
    http.expectNone(() => true);
    d.reload();
    http.expectOne(item).flush(wire.replace('"stock":5', '"stock":3'));
    expect(d.balance).toBe(1);
    expect(d.blocked).toBe(false);
    http.expectNone(() => true);
  },
);

it('requires a new review on each conflict and retains exact draft cents', () => {
  const d = open('Edit product').componentInstance;
  d.fields.price.setValue('9007199254740993.01');
  for (const version of ['second', 'third']) {
    d.submit();
    const put = http.expectOne({ method: 'PUT', url: item });
    expect(put.request.body).toContain('"price":9007199254740993.01');
    put.flush({ title: 'Conflict' }, conflict);
    d.reload();
    http.expectOne(item).flush(wire.replace('opaque', version));
    expect(d.current()?.version).toBe(version);
    expect(d.reviewed()).toBe(false);
    expect(d.blocked).toBe(true);
    d.reviewed.set(true);
  }
});

it('never repeats a confirmed delete when the subsequent list refresh fails', () => {
  const d = open('Delete product').componentInstance;
  d.submit();
  http.expectOne(item).flush(null, empty);
  http.expectOne(url).flush(null, { status: 503, statusText: 'Unavailable' });
  expect(d.store.mutating()).toBe(false);
  expect(d.store.readFailure()?.status).toBe(503);
  d.submit();
  d.store.refresh();
  http.expectOne(url).flush('[]');
  expect(d.store.readFailure()).toBeNull();
});
