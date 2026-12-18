export interface Product {
  id: number;
  name: string;
  description: string | null;
  /** Exact EUR decimal text. Never convert through Number. */
  price: string;
  stock: number;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  version: string;
}
interface ProductDetails {
  name: string;
  description?: string | null;
  price: string;
}
export interface CreateProductRequest extends ProductDetails {
  stock: number;
}
export interface UpdateProductRequest extends ProductDetails {
  version: string;
}

export interface ProblemDetails {
  type?: string;
  title: string;
  status: number;
  detail?: string;
  instance?: string;
  code?:
    | 'validation_failed'
    | 'product_not_found'
    | 'insufficient_stock'
    | 'stock_overflow'
    | 'concurrency_conflict'
    | 'identifier_capacity_exhausted'
    | 'internal_error';
  traceId?: string;
  errors?: Record<string, string[]>;
}
