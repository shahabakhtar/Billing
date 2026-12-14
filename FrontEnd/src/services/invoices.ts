import type { ListState } from '@/api/pagination'
import type { PaginatedResponse } from '@/api/types'
import type { CurrencyCode } from '@/lib/currencies'
import type { InvoiceKind, InvoiceStatus, OrganizationInvoice, OrganizationInvoiceDetails, SubscriptionStatus } from '@/services/organizations'
import type { BillingInterval } from './plans'
import { api } from '@/api/http'
import { toPaginationRequest } from '@/api/pagination'

export interface InvoiceListItem extends OrganizationInvoice {
  organizationId: string
  organizationName: string
}

export interface InvoicePayment {
  amount: number
  currency: CurrencyCode
  paidAt: string
  reference?: string | null
  notes?: string | null
  recordedByName?: string | null
  recordedAt: string
  receipt?: { fileName: string, contentType: string, sizeBytes: number } | null
}

export interface InvoiceDetails {
  organizationId: string
  organizationName: string
  subscriptionStatus: SubscriptionStatus
  invoice: OrganizationInvoiceDetails
  payment?: InvoicePayment | null
}

/** What the Record payment dialog shows: the dates it accepts and what paying on the chosen one does. */
export interface PaymentOptions {
  invoiceId: string
  number: string
  organizationName: string
  currency: CurrencyCode
  amount: number
  interval: BillingInterval
  earliestDate: string
  latestDate: string
  paymentDate: string
  periodStart: string
  periodLastDay: string
  endsTrial: boolean
  extras: string
  ownerName: string
}

export interface RecordPaymentRequest {
  paymentDate: string
  reference: string
  notes: string
  receipt: File | null
}

export interface InvoiceFilters extends Record<string, unknown> {
  status: InvoiceStatus[]
  kind: InvoiceKind[]
  /** Both as "2026-12-01..2026-12-31". */
  issued: string
  due: string
}

export type InvoiceSort = 'newest' | 'issued' | 'due' | 'amount'
export type InvoiceListState = ListState<InvoiceFilters, InvoiceSort>

const sortColumns = { newest: '', issued: 'issued', due: 'due', amount: 'amount' } as const satisfies Record<InvoiceSort, string>
const invoice = (id: string) => `/api/admin/invoices/${encodeURIComponent(id)}`

/** POST /api/admin/invoices/list: every organization's invoices, newest first. Search matches number and organization. Needs `read_invoices`. */
export function listInvoices(state: InvoiceListState) {
  const request = toPaginationRequest(state, sortColumns)
  const { issued, due, ...filters } = (request.filters ?? {}) as Record<string, unknown>
  for (const [name, range] of [['issued', issued], ['due', due]] as const) {
    if (typeof range !== 'string') continue
    const [from, to] = range.split('..')
    Object.assign(filters, { [`${name}From`]: from, [`${name}To`]: to })
  }
  return api.post<PaginatedResponse<InvoiceListItem>>('/api/admin/invoices/list', {
    ...request,
    // With no column chosen the API's own order applies.
    sortBy: request.sortBy || undefined,
    sortMode: request.sortBy ? request.sortMode : undefined,
    filters,
  })
}

/** GET /api/admin/invoices/{id}: the invoice as issued and its payment. Needs `read_invoices`. */
export function getInvoice(id: string) {
  return api.get<InvoiceDetails>(invoice(id))
}

/** GET /api/admin/invoices/{id}/pdf. Needs `read_invoices`. */
export function downloadInvoicePdf(id: string) {
  return api.get<Blob>(`${invoice(id)}/pdf`, { responseType: 'blob' })
}

/** GET /api/admin/invoices/{id}/receipt: the file attached to the payment. Needs `read_invoices`. */
export function downloadPaymentReceipt(id: string) {
  return api.get<Blob>(`${invoice(id)}/receipt`, { responseType: 'blob' })
}

/** GET /api/admin/invoices/{id}/payment-options. Needs `record_payments`. */
export function getPaymentOptions(id: string, paymentDate?: string) {
  return api.get<PaymentOptions>(`${invoice(id)}/payment-options`, { params: { paymentDate } })
}

/** POST /api/admin/invoices/{id}/payments: records the full amount. It can't be undone. Needs `record_payments`. */
export function recordPayment(id: string, request: RecordPaymentRequest) {
  const form = new FormData()
  form.append('PaymentDate', request.paymentDate)
  if (request.reference.trim()) form.append('Reference', request.reference.trim())
  if (request.notes.trim()) form.append('Notes', request.notes.trim())
  if (request.receipt) form.append('receipt', request.receipt)
  // Without this the client's JSON default would turn the form into JSON and drop the file.
  return api.post<void>(`${invoice(id)}/payments`, form, { headers: { 'Content-Type': 'multipart/form-data' } })
}
