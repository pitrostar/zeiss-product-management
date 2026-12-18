import { HttpClient, HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { LosslessNumber, parse, stringify } from 'lossless-json';
import { catchError, defer, map, Observable, throwError } from 'rxjs';
import { CreateProductRequest, Product, ProblemDetails, UpdateProductRequest } from './product';
import { maxStock } from './validation';

const url = '/api/products';

// HttpClient's default JSON decoder would already have rounded large prices.
function decode<T>(text: string | null): T {
  if (!text) throw new Error('Missing product response');
  return parse(text, (key, value) =>
    value instanceof LosslessNumber ? (key === 'price' ? value.toString() : Number(value)) : value,
  ) as T;
}

export const exactPrice = /^(0|[1-9]\d{0,15})(\.\d{1,2}0*)?$/;

function encode(
  request: CreateProductRequest | UpdateProductRequest,
  fields: { stock: number } | { version: string },
) {
  if (typeof request.price !== 'string' || !exactPrice.test(request.price)) {
    throw new RangeError('Expected an exact EUR amount in whole cents.');
  }
  const { name, description, price } = request;
  return {
    headers: { 'Content-Type': 'application/json' },
    body: stringify({
      name,
      description,
      price: new LosslessNumber(price),
      ...fields,
    }),
  };
}

function failure(error: unknown): Observable<never> {
  if (error instanceof RangeError)
    return throwError(
      () =>
        ({ status: 400, title: error.message, code: 'validation_failed' }) satisfies ProblemDetails,
    );
  if (error instanceof HttpErrorResponse) {
    try {
      const body = typeof error.error === 'string' ? JSON.parse(error.error) : error.error;
      if (typeof body?.title === 'string')
        return throwError(() => ({ ...body, status: error.status }));
    } catch {
      /* A proxy can return plain text. */
    }
  }
  const problem: ProblemDetails = {
    status: error instanceof HttpErrorResponse ? error.status : 0,
    title: 'Could not complete the product request.',
  };
  return throwError(() => problem);
}

@Injectable({ providedIn: 'root' })
export class ProductApiService {
  private readonly http = inject(HttpClient);

  list() {
    return this.read<Product[]>(url);
  }
  get(id: number) {
    return this.read<Product>(`${url}/${id}`);
  }
  search(name: string) {
    return this.read<Product[]>(url + '/search', { name });
  }
  stockLevel(min: number, max: number) {
    return this.read<Product[]>(url + '/stock-level', { min, max });
  }

  create(request: CreateProductRequest): Observable<HttpResponse<Product>> {
    return defer(() =>
      this.http.request('POST', url, {
        ...encode(request, { stock: request.stock }),
        observe: 'response',
        responseType: 'text',
      }),
    ).pipe(
      map((response) => response.clone({ body: decode<Product>(response.body) })),
      catchError(failure),
    );
  }
  update(id: number, request: UpdateProductRequest): Observable<void> {
    return defer(() =>
      this.http.request<void>('PUT', `${url}/${id}`, encode(request, { version: request.version })),
    ).pipe(catchError(failure));
  }
  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${url}/${id}`).pipe(catchError(failure));
  }
  addToStock(id: number, quantity: number) {
    return this.adjust(id, `${url}/${id}/add-to-stock/${quantity}`);
  }
  decrementStock(id: number, quantity: number) {
    return this.adjust(id, `${url}/${id}/decrement-stock/${quantity}`);
  }
  private adjust(id: number, path: string) {
    return this.http.post(path, null, { responseType: 'text' }).pipe(
      map((text) => {
        const result = decode<Product>(text);
        if (
          result?.id !== id ||
          !Number.isInteger(result.stock) ||
          result.stock < 0 ||
          result.stock > maxStock
        )
          throw new Error('Unconfirmed stock balance');
        return result;
      }),
      catchError(failure),
    );
  }
  private read<T>(path: string, params?: Record<string, string | number>) {
    return this.http
      .get(path, { params, responseType: 'text' })
      .pipe(map(decode<T>), catchError(failure));
  }
}
