import { computed, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, finalize, map, Observable, Subject, switchMap } from 'rxjs';
import { CreateProductRequest, ProblemDetails, Product, UpdateProductRequest } from './product';
import { ProductApiService } from './product-api.service';

interface StockRange {
  min: number;
  max: number;
}

@Injectable()
export class ProductsStore {
  private readonly api = inject(ProductApiService);
  private readonly reads = new Subject<void>();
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
        switchMap(() => {
          this.reading.set(true);
          this.readError.set(null);
          return this.query().pipe(
            catchError((error: ProblemDetails) => {
              this.readError.set(error);
              return EMPTY;
            }),
            finalize(() => this.reading.set(false)),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((products) => this.rows.set(products));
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
    this.reads.next();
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
    this.mutate(this.api.create(request));
  }
  update(id: number, request: UpdateProductRequest) {
    this.mutate(this.api.update(id, request));
  }
  delete(id: number) {
    this.mutate(this.api.delete(id));
  }
  addToStock(id: number, quantity: number) {
    this.mutate(this.api.addToStock(id, quantity));
  }
  decrementStock(id: number, quantity: number) {
    this.mutate(this.api.decrementStock(id, quantity));
  }

  private mutate(operation: Observable<unknown>) {
    if (this.writing()) return;
    this.writing.set(true);
    this.writeError.set(null);
    operation.pipe(finalize(() => this.writing.set(false))).subscribe({
      next: () => this.refresh(),
      error: (error: ProblemDetails) => this.writeError.set(error),
    });
  }
}
