import axios from 'axios'
import { API_BASE, authHeaders, del, get, getPage, post, put, upload, newIdempotencyKey } from './http'
import type * as T from './types'

// ===== Auth =====
export const authApi = {
  login: (email: string, password: string) => post<T.LoginResponse>('/auth/login', { email, password }),
  logout: () => axios.post(`${API_BASE}/auth/logout`, null, { withCredentials: true, headers: authHeaders }).catch(() => undefined),
  logoutAll: () => post<void>('/auth/logout-all'),
  me: () => get<T.MeResponse>('/auth/me'),
  switchShop: (shopId: T.Guid) => post<T.LoginResponse>('/auth/switch-shop', { shopId }, { headers: authHeaders }),
  changePassword: (currentPassword: string, newPassword: string) => post<T.LoginResponse>('/auth/change-password', { currentPassword, newPassword }),
  forgotPassword: (email: string) => post<void>('/auth/forgot-password', { email }),
  tokenInfo: (token: string) => get<T.TokenInfo>('/auth/token-info', { token }),
  resetPassword: (token: string, newPassword: string) => post<void>('/auth/reset-password', { token, newPassword }),
  acceptInvitation: (token: string, password: string, displayName?: string) =>
    post<T.LoginResponse>('/auth/accept-invitation', { token, password, displayName }, { headers: authHeaders }),
  signup: (body: T.SignupInput) => post<T.LoginResponse>('/auth/signup', body, { headers: authHeaders }),
  verifyEmail: (token: string) => post<void>('/auth/verify-email', { token }),
  resendVerification: () => post<void>('/auth/resend-verification'),
}

// ===== Billing (plans and the shop's subscription) =====
export const billingApi = {
  plans: (country?: string) => get<T.PlansResponse>('/billing/plans', { country }),
  config: () => get<T.BillingConfig>('/billing/config'),
  subscription: () => get<T.Subscription>('/billing/subscription'),
  checkout: (plan: T.PlanId) => post<T.CheckoutResult>('/billing/checkout', { plan }),
  cancel: () => post<T.Subscription>('/billing/cancel'),
}

// ===== Users / settings =====
export const usersApi = {
  list: () => get<T.UserAdmin[]>('/users'),
  assignable: () => get<T.UserAdmin[]>('/users/assignable'),
  invite: (body: { email: string; displayName: string; role: T.Role }) => post<T.UserLink>('/users', body),
  update: (id: T.Guid, body: { displayName: string; role: T.Role; isActive: boolean }) => put<T.UserAdmin>(`/users/${id}`, body),
  resetLink: (id: T.Guid) => post<T.UserLink>(`/users/${id}/reset-link`),
  grantShop: (id: T.Guid, shopId: T.Guid, role: T.Role) => post<T.UserAdmin>(`/users/${id}/shops`, { shopId, role }),
  revokeShop: (id: T.Guid, shopId: T.Guid) => del(`/users/${id}/shops/${shopId}`),
}

export const settingsApi = {
  get: () => get<T.ShopSettings>('/settings'),
  update: (body: T.UpdateShopSettings) => put<T.ShopSettings>('/settings', body),
  uploadLogo: (file: File) => upload<T.ShopSettings>('/settings/logo', file),
  removeLogo: () => del('/settings/logo'),
  integrations: () => get<T.IntegrationsStatus>('/settings/integrations'),
  branches: () => get<T.Branch[]>('/settings/branches'),
  createBranch: (body: { name: string; phone?: string | null; addressLine?: string | null; city?: string | null; copyTemplates: boolean; copyCatalog: boolean }) =>
    post<T.Branch>('/settings/branches', body),
  setBranchActive: (id: T.Guid, value: boolean) => post<void>(`/settings/branches/${id}/active?value=${value}`),
}

export const templatesApi = {
  list: (includeInactive = true) => get<T.MessageTemplate[]>('/templates', { includeInactive }),
  tokens: () => get<T.TemplateToken[]>('/templates/tokens'),
  create: (body: { key: string; title: string; body: string; isActive: boolean }) => post<T.MessageTemplate>('/templates', body),
  update: (id: T.Guid, body: { title: string; body: string; isActive: boolean }) => put<T.MessageTemplate>(`/templates/${id}`, body),
  remove: (id: T.Guid) => del(`/templates/${id}`),
  restoreDefault: (id: T.Guid) => post<T.MessageTemplate>(`/templates/${id}/restore-default`),
}

// ===== CRM =====
export const customersApi = {
  search: (params: { q?: string; tag?: string; skip?: number; take?: number; sortBy?: string; sortDir?: string }) => getPage<T.Customer>('/customers', params),
  get: (id: T.Guid) => get<T.Customer>(`/customers/${id}`),
  summary: (id: T.Guid) => get<T.CustomerSummary>(`/customers/${id}/summary`),
  duplicates: (phone: string, excludeId?: T.Guid) => get<T.DuplicateCustomer[]>('/customers/duplicates', { phone, excludeId }),
  create: (body: T.CustomerInput) => post<T.Customer>('/customers', body),
  update: (id: T.Guid, body: T.CustomerInput) => put<T.Customer>(`/customers/${id}`, body),
  remove: (id: T.Guid) => del(`/customers/${id}`),
  merge: (targetId: T.Guid, sourceCustomerId: T.Guid) => post<T.Customer>(`/customers/${targetId}/merge`, { sourceCustomerId }),
  import: (file: File, dryRun: boolean) => upload<T.ImportResult>('/customers/import', file, undefined, { dryRun }),
}

export const devicesApi = {
  search: (params: { q?: string; customerId?: T.Guid; skip?: number; take?: number }) => getPage<T.Device>('/devices', params),
  get: (id: T.Guid) => get<T.Device>(`/devices/${id}`),
  create: (body: T.DeviceInput & { customerId: T.Guid }) => post<T.Device>('/devices', body),
  update: (id: T.Guid, body: T.DeviceInput) => put<T.Device>(`/devices/${id}`, body),
  remove: (id: T.Guid) => del(`/devices/${id}`),
}

// ===== Orders =====
export const ordersApi = {
  search: (params: T.OrderSearch) => getPage<T.RepairOrder>('/orders', params),
  board: (params: { q?: string; technicianId?: T.Guid; mine?: boolean }) => get<T.OrderBoard>('/orders/board', params),
  get: (id: T.Guid) => get<T.RepairOrder>(`/orders/${id}`),
  create: (body: T.CreateOrderInput, idempotencyKey = newIdempotencyKey()) => post<T.RepairOrder>('/orders', body, { idempotencyKey }),
  update: (id: T.Guid, body: { issueDescription: string; notes?: string | null; issueCategory?: string | null; warrantyDays?: number | null }) =>
    put<T.RepairOrder>(`/orders/${id}`, body),
  remove: (id: T.Guid) => del(`/orders/${id}`),
  plan: (id: T.Guid, body: { assignedTechnicianId?: T.Guid | null; priority: T.Priority; promisedAtUtc?: string | null }) => put<T.RepairOrder>(`/orders/${id}/plan`, body),
  setAgreedPrice: (id: T.Guid, amount: number | null, currency?: string) => put<T.RepairOrder>(`/orders/${id}/quote`, { amount, currency }),
  changeStatus: (id: T.Guid, body: T.ChangeStatusInput) => post<T.ChangeStatusResult>(`/orders/${id}/status`, body),
  history: (id: T.Guid) => get<T.StatusHistoryItem[]>(`/orders/${id}/history`),
  warrantyClaim: (id: T.Guid, issueDescription: string, notes?: string) => post<T.RepairOrder>(`/orders/${id}/warranty-claim`, { issueDescription, notes }),
  regenerateToken: (id: T.Guid) => post<T.RepairOrder>(`/orders/${id}/tracking-token`),
  setUnlock: (id: T.Guid, method: T.UnlockMethod, value?: string | null) => put<void>(`/orders/${id}/unlock`, { method, value }),
  revealUnlock: (id: T.Guid) => post<T.UnlockSecret>(`/orders/${id}/unlock/reveal`),
  saveSignature: (id: T.Guid, kind: T.SignatureKind, signerName: string, imageDataUrl: string) =>
    post<T.RepairOrder>(`/orders/${id}/signatures`, { kind, signerName, imageDataUrl }),
  suggestions: (id: T.Guid, ai = false) => get<T.RepairSuggestion>(`/orders/${id}/suggestions`, { ai }),

  notes: (id: T.Guid) => get<T.OrderNote[]>(`/orders/${id}/notes`),
  addNote: (id: T.Guid, body: string, isPublic: boolean) => post<T.OrderNote>(`/orders/${id}/notes`, { body, isPublic }),
  attachments: (id: T.Guid) => get<T.OrderAttachment[]>(`/orders/${id}/attachments`),
  addLink: (id: T.Guid, url: string, label?: string) => post<T.OrderAttachment>(`/orders/${id}/attachments`, { url, label }),
  uploadAttachment: (id: T.Guid, file: File, label?: string) => upload<T.OrderAttachment>(`/orders/${id}/attachments/upload`, file, label ? { label } : undefined),
  deleteAttachment: (id: T.Guid, attachmentId: T.Guid) => del(`/orders/${id}/attachments/${attachmentId}`),
  reception: (id: T.Guid) => get<T.ReceptionChecklist | null>(`/orders/${id}/checklist`),
  saveReception: (id: T.Guid, body: T.ReceptionChecklist) => put<T.ReceptionChecklist>(`/orders/${id}/checklist`, body),
  qa: (id: T.Guid) => get<T.QaChecklist | null>(`/orders/${id}/qa`),
  saveQa: (id: T.Guid, body: T.QaChecklist & { approve: boolean }) => put<T.QaChecklist>(`/orders/${id}/qa`, body),
  previewMessage: (id: T.Guid, templateKey: string) => get<T.MessagePreview>(`/orders/${id}/messages/preview`, { templateKey }),
  sendMessage: (id: T.Guid, body: { templateKey: string; channel?: T.NotificationChannel | null; customBody?: string | null }) =>
    post<T.NotificationResult>(`/orders/${id}/messages`, body),
  logManualMessage: (id: T.Guid, body: { channel: T.NotificationChannel; templateKey?: string | null; body: string }) =>
    post<T.OutboxMessage>(`/orders/${id}/messages/manual`, body),
  messages: (id: T.Guid) => get<T.OutboxMessage[]>(`/orders/${id}/messages`),

  quotes: (id: T.Guid) => get<T.Quote[]>(`/orders/${id}/quotes`),
  createQuote: (id: T.Guid, body: T.QuoteInput) => post<T.Quote>(`/orders/${id}/quotes`, body),
  updateQuote: (id: T.Guid, quoteId: T.Guid, body: T.QuoteInput) => put<T.Quote>(`/orders/${id}/quotes/${quoteId}`, body),
  sendQuote: (id: T.Guid, quoteId: T.Guid, body: { validDays?: number | null; enqueueOutbox?: boolean; channel?: T.NotificationChannel | null }) =>
    post<T.QuoteActionResult>(`/orders/${id}/quotes/${quoteId}/send`, body),
  approveQuote: (id: T.Guid, quoteId: T.Guid, note?: string) => post<T.QuoteActionResult>(`/orders/${id}/quotes/${quoteId}/approve`, { note }),
  rejectQuote: (id: T.Guid, quoteId: T.Guid, note?: string) => post<T.QuoteActionResult>(`/orders/${id}/quotes/${quoteId}/reject`, { note }),

  financials: (id: T.Guid) => get<T.OrderFinancials>(`/orders/${id}/financials`),
  payments: (id: T.Guid) => get<T.OrderPayment[]>(`/orders/${id}/payments`),
  addPayment: (id: T.Guid, body: { amount: number; currency: string; method: T.PaymentMethod; reference?: string | null }, idempotencyKey = newIdempotencyKey()) =>
    post<T.OrderPayment>(`/orders/${id}/payments`, body, { idempotencyKey }),
  refundPayment: (id: T.Guid, paymentId: T.Guid, body: { amount: number; method: T.PaymentMethod; reason: string }) =>
    post<T.OrderPayment>(`/orders/${id}/payments/${paymentId}/refund`, body, { idempotencyKey: newIdempotencyKey() }),
}

// ===== Dashboard / reports / admin =====
export const dashboardApi = {
  summary: () => get<T.DashboardSummary>('/dashboard/summary'),
  revenue: (days = 30) => get<T.RevenuePoint[]>('/dashboard/revenue', { days }),
  consolidated: () => get<T.ConsolidatedDashboard>('/dashboard/consolidated'),
}

export type ReportRange = { from?: string; to?: string }
export const reportsApi = {
  revenue: (r: ReportRange, groupBy = 'day') => get<T.RevenueReport>('/reports/revenue', { ...r, groupBy }),
  margins: (r: ReportRange) => get<T.MarginReport>('/reports/margins', r),
  repairTimes: (r: ReportRange) => get<T.RepairTimesReport>('/reports/repair-times', r),
  quotes: (r: ReportRange) => get<T.QuoteStatsReport>('/reports/quotes', r),
  topIssues: (r: ReportRange) => get<T.TopIssuesReport>('/reports/top-issues', r),
  technicians: (r: ReportRange) => get<T.TechniciansReport>('/reports/technicians', r),
  warranty: (r: ReportRange) => get<T.WarrantyReport>('/reports/warranty', r),
  feedback: (r: ReportRange) => get<T.FeedbackReport>('/reports/feedback', r),
}

export const auditApi = {
  search: (params: { entityType?: string; entityId?: T.Guid; action?: string; userId?: T.Guid; dateFrom?: string; dateTo?: string; skip?: number; take?: number }) =>
    getPage<T.AuditEvent>('/audit', params),
}

export const notificationsApi = {
  list: (params: { status?: T.OutboxStatus; skip?: number; take?: number }) => getPage<T.OutboxMessage>('/notifications', params),
  retry: (id: T.Guid) => post<T.OutboxMessage>(`/notifications/${id}/retry`),
  cancel: (id: T.Guid) => post<T.OutboxMessage>(`/notifications/${id}/cancel`),
}

// ===== Public portal (no session) =====
const publicHttp = axios.create({ baseURL: API_BASE })
export const portalApi = {
  get: async (token: string) => (await publicHttp.get<T.ApiResponse<T.PublicTracking>>(`/public/orders/${encodeURIComponent(token)}`)).data.data,
  approve: async (token: string, quoteId: T.Guid, note?: string) =>
    (await publicHttp.post<T.ApiResponse<T.PublicTracking>>(`/public/orders/${encodeURIComponent(token)}/quotes/${quoteId}/approve`, { note })).data.data,
  reject: async (token: string, quoteId: T.Guid, note?: string) =>
    (await publicHttp.post<T.ApiResponse<T.PublicTracking>>(`/public/orders/${encodeURIComponent(token)}/quotes/${quoteId}/reject`, { note })).data.data,
  paymentLink: async (token: string) =>
    (await publicHttp.post<T.ApiResponse<{ url: string; amount: number; currency: string }>>(`/public/orders/${encodeURIComponent(token)}/payment-link`)).data.data,
  feedback: async (token: string, score: number, comment?: string) =>
    (await publicHttp.post<T.ApiResponse<{ saved: boolean; googleReviewUrl?: string | null }>>(`/public/orders/${encodeURIComponent(token)}/feedback`, { score, comment })).data.data,
  pdfUrl: (token: string, doc: 'quote' | 'warranty') => `${API_BASE}/public/orders/${encodeURIComponent(token)}/${doc}.pdf`,
}

// ===== Exports (binary) =====
export const exportPaths = {
  customers: '/customers/export',
  report: (name: string) => `/reports/${name}/export`,
}

// ===== Effi ERP =====
export const effiApi = {
  settings: () => get<T.EffiSettings>('/effi/settings'),
  updateSettings: (body: T.UpdateEffiSettings) => put<T.EffiSettings>('/effi/settings', body),
  articles: (q: string) => get<T.EffiArticle[]>('/effi/articles', { q }),
  customers: (q: string) => get<T.EffiCustomer[]>('/effi/customers', { q }),
  linkCustomer: (customerId: T.Guid, effiClientCode: number | null) => put<number | null>(`/effi/customers/${customerId}/link`, { effiClientCode }),
  order: (orderId: T.Guid) => get<T.OrderEffi>(`/effi/orders/${orderId}`),
  addLine: (orderId: T.Guid, body: { effiArticleId: number; quantity: number; unitPrice?: number | null; isLabor?: boolean }) =>
    post<T.OrderEffi>(`/effi/orders/${orderId}/lines`, body, { idempotencyKey: newIdempotencyKey() }),
  updateLine: (orderId: T.Guid, lineId: T.Guid, body: { quantity: number; unitPrice: number }) => put<T.OrderEffi>(`/effi/orders/${orderId}/lines/${lineId}`, body),
  removeLine: (orderId: T.Guid, lineId: T.Guid) => del<T.OrderEffi>(`/effi/orders/${orderId}/lines/${lineId}`),
  createRemission: (orderId: T.Guid) => post<T.OrderEffi>(`/effi/orders/${orderId}/remission`),
}

