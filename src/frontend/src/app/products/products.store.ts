import { DestroyRef, computed, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  ReplaySubject,
  forkJoin,
  throwError,
  catchError,
  EMPTY,
  finalize,
  map,
  Observable,
  Subject,
  switchMap,
} from 'rxjs';
import { CreateProductRequest, ProblemDetails, Product, UpdateProductRequest } from './product';
import { ProductApiService } from './product-api.service';

interface StockRange {
  min: number;
  max: number;
}

export const isLow = (stock: number) => stock > 0 && stock <= 5;

@Injectable()
export class ProductsStore {
  private readonly api = inject(ProductApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reads = new Subject<boolean>();
  private readonly inventory = signal<readonly Product[] | null>(null);
  readonly readFailure = computed(() => this.readError());
  readonly summary = computed(() => {
    const all = this.inventory();
    return (
      all && {
        count: all.length,
        total: all.reduce((sum, p) => sum + p.stock, 0),
        low: all.filter((p) => isLow(p.stock)).length,
        empty: all.filter((p) => !p.stock).length,
      }
    );
  });
  private readonly rows = signal<readonly Product[]>([]);
  private readonly reading = signal(false);
  private readonly writing = signal(false);
  private readonly readError = signal<ProblemDetails | null>(null);
  private readonly writeError = signal<ProblemDetails | null>(null);
  private readonly selectedId = signal<number | null>(null);
  private name = '';
  private range?: StockRange;

  readonly products = this.rows.asReadonly();
  readonly loading = this.reading.asReadonly();
  readonly mutating = this.writing.asReadonly();
  readonly error = computed(() => this.writeError() ?? this.readError());
  readonly selectedProduct = computed(
    () => this.rows().find((p) => p.id === this.selectedId()) ?? null,
  );

  constructor() {
    this.reads
      .pipe(
        switchMap((refresh) => {
          this.reading.set(true);
          this.readError.set(null);
          const filtered = !!(this.name || this.range);
          const query = this.query();
          const result =
            filtered && (refresh || !this.inventory()) && this.dashboard
              ? forkJoin({ rows: query, all: this.api.list() })
              : query.pipe(map((rows) => ({ rows, all: filtered ? this.inventory() : rows })));
          return result.pipe(
            catchError((error: ProblemDetails) => {
              if (refresh) this.inventory.set(null);
              this.readError.set(error);
              return EMPTY;
            }),
            finalize(() => this.reading.set(false)),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe(({ rows, all }) => {
        this.rows.set(rows);
        this.inventory.set(all);
      });
  }

  private dashboard = false;
  setFilters(name: string, range?: StockRange) {
    this.dashboard = true;
    this.name = name;
    this.range = range;
    this.reads.next(false);
  }
  select(id: number | null) {
    this.selectedId.set(id);
  }
  search(name: string) {
    this.name = name;
    this.refresh();
  }
  filterStock(range?: StockRange) {
    this.range = range;
    this.refresh();
  }
  refresh() {
    this.writeError.set(null);
    this.inventory.set(null);
    this.reads.next(true);
  }

  private query() {
    const range = this.range;
    if (!this.name) return range ? this.api.stockLevel(range.min, range.max) : this.api.list();
    const matches = this.api.search(this.name);
    return range
      ? matches.pipe(
          map((rows) => rows.filter((p) => p.stock >= range.min && p.stock <= range.max)),
        )
      : matches;
  }

  create(request: CreateProductRequest) {
    return this.mutate(this.api.create(request));
  }
  update(id: number, request: UpdateProductRequest) {
    return this.mutate(this.api.update(id, request));
  }
  delete(id: number) {
    return this.mutate(this.api.delete(id));
  }
  addToStock(id: number, quantity: number) {
    return this.mutate(this.api.addToStock(id, quantity));
  }
  decrementStock(id: number, quantity: number) {
    return this.mutate(this.api.decrementStock(id, quantity));
  }

  // Eager, single execution even if several observers consume the result.
  private mutate<T>(operation: Observable<T>): Observable<T> {
    if (this.writing())
      return throwError(() => ({ status: 409, title: 'Another change is in progress.' }));
    const result = new ReplaySubject<T>(1);
    this.writing.set(true);
    this.writeError.set(null);
    operation
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.writing.set(false)),
      )
      .subscribe({
        next: (value) => {
          this.refresh();
          result.next(value);
        },
        error: (error: ProblemDetails) => {
          this.writeError.set(error);
          result.error(error);
        },
        complete: () => result.complete(),
      });
    return result.asObservable();
  }
}
