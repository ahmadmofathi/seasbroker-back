import { api, SeasBrokerApiError } from './client';
import { getCollectionToken } from './auth';
import type { NotificationRecord, PaginatedResponse } from './types';

/* ------------------------------------------------------------------ types */

export type VesselStatusLabel = 'Available' | 'Busy' | 'UnderMaintenance' | 'Inactive';
export type VesselTypeLabel = string;
export type ApprovalStatus = 'Pending' | 'Approved' | 'Rejected';

export interface AreaDefinition { name: string; group?: string | null }
export interface SpecField { key: string; label: string; kind: 'number' | 'bool' | 'text' | 'choice'; unit?: string | null; options?: string[] | null }
export interface VesselDocument { id: string; docType: string; fileName: string; expiresOn: string; expired: boolean; expiringSoon: boolean }
export interface BookedPeriod { id: string; from: string; to: string }
export interface ClientProfile { name?: string | null; email?: string | null; companyName?: string | null; phone?: string | null; country?: string | null; projectField?: string | null; jobRole?: string | null }
export interface CharterMessage { id: string; quotationId: string; senderUserId: string; senderName?: string | null; mine: boolean; body: string; created: string }

export interface CharterConfig {
  specFields: Record<string, SpecField[]>;
  documentTypes: string[];
  currency: string;
  areas: AreaDefinition[];
  vesselTypes: VesselTypeLabel[];
  vesselStatuses: VesselStatusLabel[];
  cancellationRules: { freeDaysBeforeStart: number; lateFeePercent: number };
}

export interface CharterVessel {
  id: string;
  name: string;
  imoNumber?: string | null;
  /** 9-digit AIS identity used for live tracking. */
  mmsi?: string | null;
  /** Last live AIS position; null until the vessel has an MMSI and has been seen. */
  position?: VesselPosition | null;
  vesselType: VesselTypeLabel;
  capacity: number;
  operatingArea?: string | null;
  dailyRate?: number | null;
  mobilizationCost?: number | null;
  demobilizationCost?: number | null;
  currency: string;
  status: VesselStatusLabel;
  availabilityStatus: VesselStatusLabel;
  approvalStatus: ApprovalStatus;
  companyId?: string | null;
  companyName?: string | null;
  flagCountry?: string | null;
  notes?: string | null;
  currentPort?: string | null;
  yearBuilt?: number | null;
  classSociety?: string | null;
  crewCount?: number | null;
  specs: Record<string, string | number | boolean>;
  documents: VesselDocument[];
  bookedPeriods: BookedPeriod[];
  companyApprovalStatus?: ApprovalStatus | null;
  imageUrls: string[];
  created: string;
}

export interface VesselPosition {
  latitude: number;
  longitude: number;
  speedKnots?: number | null;
  courseDegrees?: number | null;
  /** UTC time of the AIS report. */
  at: string;
  nearestPort?: string | null;
  nearestPortCountry?: string | null;
  nearestPortKm?: number | null;
}

export interface CostBreakdown {
  dailyRate: number;
  durationDays: number;
  totalRentalCost: number;
  mobilizationCost: number;
  demobilizationCost: number;
  estimatedTotalCost: number;
  currency: string;
}

export interface CharterMatch {
  id: string;
  charterRequestId?: string;
  requestReference?: string | null;
  rank: number;
  label: string;
  score: number;
  explanation: string;
  breakdown: Record<string, number>;
  vessel?: CharterVessel | null;
  costs: CostBreakdown;
}

export type RequestStatus =
  | 'Draft' | 'Submitted' | 'UnderReview' | 'Matched' | 'QuotationRequested' | 'QuotationSent'
  | 'Accepted' | 'Rejected' | 'Cancelled' | 'Completed';

export interface CharterRequest {
  id: string;
  referenceNumber: string;
  clientUserId: string;
  clientName?: string | null;
  clientEmail?: string | null;
  client?: ClientProfile | null;
  area: string;
  vesselType: string;
  durationDays: number;
  requiredCapacity: number;
  startDate: string;
  endDate: string;
  additionalRequirements?: string | null;
  status: RequestStatus;
  submittedAt?: string | null;
  matchedAt?: string | null;
  created: string;
  quotationCount: number;
  matches?: CharterMatch[] | null;
}

export type QuotationStatus = 'Requested' | 'Submitted' | 'Accepted' | 'Rejected' | 'Declined' | 'Expired' | 'Withdrawn';

/** The client's own price in answer to a quotation. Pending until the company replies. */
export interface CounterOffer { costs: CostBreakdown; notes?: string | null; at: string; pending: boolean }

export interface CharterQuotation {
  id: string;
  charterRequestId: string;
  requestReference: string;
  clientName?: string | null;
  client?: ClientProfile | null;
  area: string;
  startDate: string;
  requiredCapacity: number;
  additionalRequirements?: string | null;
  status: QuotationStatus;
  vessel?: CharterVessel | null;
  companyId: string;
  companyName?: string | null;
  costs: CostBreakdown;
  counterOffer?: CounterOffer | null;
  validUntil?: string | null;
  isExpired: boolean;
  notes?: string | null;
  matchScore?: number | null;
  submittedAt?: string | null;
  respondedAt?: string | null;
  created: string;
}

export type BookingStatus = 'PendingConfirmation' | 'Confirmed' | 'InProgress' | 'Completed' | 'Cancelled';

export interface CharterBooking {
  id: string;
  referenceNumber: string;
  charterRequestId: string;
  requestReference: string;
  quotationId: string;
  vessel?: CharterVessel | null;
  companyId: string;
  companyName?: string | null;
  clientUserId: string;
  clientName?: string | null;
  startDate: string;
  endDate: string;
  status: BookingStatus;
  estimatedTotalCost: number;
  currency: string;
  costs?: CostBreakdown | null;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
  cancellationFee?: number | null;
  created: string;
}

export interface CharterCompany {
  id: string;
  name: string;
  contactEmail: string;
  phone?: string | null;
  country?: string | null;
  description?: string | null;
  approvalStatus: ApprovalStatus;
  rejectionReason?: string | null;
  vesselCount: number;
  created: string;
}

export interface CharterStats {
  totalVessels: number;
  availableVessels: number;
  busyVessels: number;
  underMaintenanceVessels: number;
  inactiveVessels: number;
  pendingVesselApprovals: number;
  pendingCompanyApprovals: number;
  activeRequests: number;
  pendingQuotations: number;
  confirmedBookings: number;
  completedCharters: number;
  totalBookedValue: number;
  currency: string;
  requestsByStatus: Record<string, number>;
  bookingsByStatus: Record<string, number>;
}

export interface SearchCriteria {
  area: string;
  vesselType: string;
  durationDays: number;
  requiredCapacity: number;
  startDate: string;
}

export interface SaveVesselBody {
  name?: string;
  imoNumber?: string;
  /** 9 digits; required when registering, and cannot be cleared. */
  mmsi?: string;
  vesselType?: string;
  capacity?: number;
  operatingArea?: string;
  dailyRate?: number;
  mobilizationCost?: number;
  demobilizationCost?: number;
  status?: string;
  flagCountry?: string;
  notes?: string;
  currentPort?: string;
  yearBuilt?: number;
  classSociety?: string;
  crewCount?: number;
  specs?: Record<string, string | number | boolean>;
}

export interface AvailabilityWindow { id: string; from: string; to: string }

/* --------------------------------------------------------------- session */

export type CharterRole = 'Client' | 'Company' | 'Superuser';
export interface CharterUser {
  id: string; email: string; displayName?: string | null; roles: string[];
  created?: string;
  /** End of this account's free trial (3 months after registering), from the API. */
  trialEndsAt?: string;
}
interface Session { accessToken: string; refreshToken: string; user: CharterUser }

// Separate from the admin/PocketBase keys so a client sign-in never replaces an admin session.
const SESSION_KEY = 'seasbroker_charter_session';
const listeners = new Set<() => void>();

export function getSession(): Session | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    return raw ? (JSON.parse(raw) as Session) : null;
  } catch {
    return null;
  }
}

function setSession(s: Session | null): void {
  if (s) localStorage.setItem(SESSION_KEY, JSON.stringify(s));
  else localStorage.removeItem(SESSION_KEY);
  listeners.forEach((l) => { l(); });
}

export function onSessionChange(fn: () => void): () => void {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

interface AuthResponse { accessToken: string; refreshToken: string; user: CharterUser }

export async function login(email: string, password: string): Promise<CharterUser> {
  const res = await api<AuthResponse>('/api/auth/login', { method: 'POST', body: { email, password } });
  setSession(res);
  return res.user;
}

export interface RegisterBody {
  email: string;
  password: string;
  displayName: string;
  accountType: 'Client' | 'Company';
  companyName?: string;
  phone?: string;
  /** ISO 3166-1 alpha-2, e.g. EG. */
  country?: string;
  projectField?: string;
  jobRole?: string;
}

export async function register(body: RegisterBody): Promise<CharterUser> {
  const res = await api<AuthResponse>('/api/auth/register', { method: 'POST', body });
  setSession(res);
  return res.user;
}

export function logout(): void {
  const s = getSession();
  setSession(null);
  if (s) {
    // Best effort: revoke the refresh token; the local session is already gone.
    void api('/api/auth/logout', { method: 'POST', token: s.accessToken, authStyle: 'bearer', body: { refreshToken: s.refreshToken } }).catch(() => undefined);
  }
}

// Refresh tokens rotate and work once, so concurrent 401s must share a single refresh.
let refreshing: Promise<Session | null> | null = null;

function refreshSession(): Promise<Session | null> {
  refreshing ??= (async () => {
    const s = getSession();
    if (!s) return null;
    try {
      const res = await api<AuthResponse>('/api/auth/refresh', { method: 'POST', body: { refreshToken: s.refreshToken } });
      setSession(res);
      return res;
    } catch {
      setSession(null);
      return null;
    }
  })().finally(() => { refreshing = null; });
  return refreshing;
}

/* ---------------------------------------------------------------- http */

type Query = Record<string, string | number | undefined>;
interface CallOptions { method?: string; body?: unknown; query?: Query; auth?: 'user' | 'admin' | 'none'; prefix?: string }

async function call<T>(path: string, o: CallOptions = {}): Promise<T> {
  const { method = 'GET', body, query, auth = 'user', prefix = '/api/charter' } = o;

  if (auth === 'admin') {
    const token = getCollectionToken();
    if (!token) throw new SeasBrokerApiError('Please sign in to continue.', 401);
    return api<T>(`${prefix}${path}`, { method, body, query, token, authStyle: 'bearer' });
  }

  const run = (token?: string) => api<T>(`${prefix}${path}`, { method, body, query, token, authStyle: 'bearer' });
  if (auth === 'none') return run();

  const s = getSession();
  if (!s) throw new SeasBrokerApiError('Please sign in to continue.', 401);
  try {
    return await run(s.accessToken);
  } catch (e) {
    if (e instanceof SeasBrokerApiError && e.status === 401) {
      const fresh = await refreshSession();
      if (fresh) return run(fresh.accessToken);
    }
    throw e;
  }
}

/* ------------------------------------------------- notifications (shared API, charter session) */

const NOTIFICATIONS = { prefix: '/api/notifications' };
export const listMyNotifications = (perPage = 20) =>
  call<PaginatedResponse<NotificationRecord>>('', { ...NOTIFICATIONS, query: { page: 1, perPage } });
export const markNotificationRead = (id: string) => call<unknown>(`/${id}/read`, { ...NOTIFICATIONS, method: 'POST' });
export const markAllNotificationsRead = () => call<unknown>('/read-all', { ...NOTIFICATIONS, method: 'POST' });

async function upload<T>(path: string, file: File, fields: Record<string, string> = {}): Promise<T> {
  const send = async (token: string) => {
    const form = new FormData();
    Object.entries(fields).forEach(([k, v]) => { form.append(k, v); });
    form.append('file', file);
    const base = (import.meta.env.VITE_API_URL as string | undefined) ?? 'https://appapi.seasbroker.com';
    const res = await fetch(`${base}/api/charter${path}`, { method: 'POST', body: form, headers: { Authorization: `Bearer ${token}` } });
    const text = await res.text();
    const parsed = text ? (JSON.parse(text) as Record<string, unknown>) : {};
    if (!res.ok) throw new SeasBrokerApiError((parsed.message as string) ?? `HTTP ${res.status}`, res.status);
    return parsed as T;
  };
  const s = getSession();
  if (!s) throw new SeasBrokerApiError('Please sign in to continue.', 401);
  try {
    return await send(s.accessToken);
  } catch (e) {
    if (e instanceof SeasBrokerApiError && e.status === 401) {
      const fresh = await refreshSession();
      if (fresh) return send(fresh.accessToken);
    }
    throw e;
  }
}

/** Opens a vessel PDF document (needs the owner's or admin's session, so it is fetched with the token). */
export async function openDocument(vesselId: string, docId: string, as: 'company' | 'admin' = 'company'): Promise<void> {
  const base = (import.meta.env.VITE_API_URL as string | undefined) ?? 'https://appapi.seasbroker.com';
  const path = as === 'admin' ? `/api/charter/admin/vessels/${vesselId}/documents/${docId}` : `/api/charter/company/vessels/${vesselId}/documents/${docId}`;
  const fetchWith = (token: string) => fetch(`${base}${path}`, { headers: { Authorization: `Bearer ${token}` } });
  let token = as === 'admin' ? getCollectionToken() : getSession()?.accessToken;
  if (!token) throw new SeasBrokerApiError('Please sign in to continue.', 401);
  let res = await fetchWith(token);
  if (res.status === 401 && as === 'company') {
    token = (await refreshSession())?.accessToken;
    if (token) res = await fetchWith(token);
  }
  if (!res.ok) throw new SeasBrokerApiError(`Could not open the document (HTTP ${res.status}).`, res.status);
  const url = URL.createObjectURL(await res.blob());
  window.open(url, '_blank', 'noopener');
  setTimeout(() => { URL.revokeObjectURL(url); }, 60000);
}

/** Absolute URL for a vessel image path returned by the API. */
export function imageUrl(path: string): string {
  const base = (import.meta.env.VITE_API_URL as string | undefined) ?? 'https://appapi.seasbroker.com';
  return `${base}${path}`;
}

const page = (p = 1, perPage = 20): Query => ({ page: p, perPage });

/* ---------------------------------------------------------------- public */

export const publicApi = {
  config: () => call<CharterConfig>('/config', { auth: 'none' }),
  vessels: (q: Query) => call<PaginatedResponse<CharterVessel>>('/vessels', { auth: 'none', query: q }),
  vessel: (id: string, q?: Query) => call<CharterVessel>(`/vessels/${id}`, { auth: 'none', query: q }),
  // Signed in, the search leaves out the user's own vessels.
  preview: (c: SearchCriteria) => call<CharterMatch[]>('/matches/preview', { auth: getSession() ? 'user' : 'none', method: 'POST', body: c }),
};

/* ---------------------------------------------------------------- client */

export interface CreateRequestBody extends SearchCriteria { additionalRequirements?: string; submit: boolean }

export const clientApi = {
  createRequest: (b: CreateRequestBody) => call<CharterRequest>('/requests', { method: 'POST', body: b }),
  submit: (id: string) => call<CharterRequest>(`/requests/${id}/submit`, { method: 'POST' }),
  requests: (p = 1, status?: string) => call<PaginatedResponse<CharterRequest>>('/requests', { query: { ...page(p), status } }),
  request: (id: string) => call<CharterRequest>(`/requests/${id}`),
  cancelRequest: (id: string) => call<CharterRequest>(`/requests/${id}/cancel`, { method: 'POST' }),
  rematch: (id: string) => call<CharterRequest>(`/requests/${id}/rematch`, { method: 'POST' }),
  requestQuotation: (id: string, matchResultId: string) =>
    call<CharterQuotation>(`/requests/${id}/quotations`, { method: 'POST', body: { matchResultId } }),
  quotations: (id: string) => call<CharterQuotation[]>(`/requests/${id}/quotations`),
  messages: (qid: string) => call<CharterMessage[]>(`/quotations/${qid}/messages`),
  sendMessage: (qid: string, body: string) => call<CharterMessage>(`/quotations/${qid}/messages`, { method: 'POST', body: { body } }),
  accept: (qid: string) => call<CharterBooking>(`/quotations/${qid}/accept`, { method: 'POST' }),
  counter: (qid: string, b: { dailyRate: number; mobilizationCost: number; demobilizationCost: number; notes?: string }) =>
    call<CharterQuotation>(`/quotations/${qid}/counter`, { method: 'POST', body: b }),
  reject: (qid: string, reason?: string) => call<CharterQuotation>(`/quotations/${qid}/reject`, { method: 'POST', body: { reason } }),
  bookings: (p = 1) => call<PaginatedResponse<CharterBooking>>('/bookings', { query: page(p) }),
  booking: (id: string) => call<CharterBooking>(`/bookings/${id}`),
  cancelBooking: (id: string, reason?: string) => call<CharterBooking>(`/bookings/${id}/cancel`, { method: 'POST', body: { reason } }),
};

/* --------------------------------------------------------------- company */

export const companyApi = {
  profile: () => call<CharterCompany>('/company/profile'),
  updateProfile: (b: Partial<CharterCompany>) => call<CharterCompany>('/company/profile', { method: 'PATCH', body: b }),
  vessels: () => call<PaginatedResponse<CharterVessel>>('/company/vessels', { query: page(1, 100) }),
  vessel: (id: string) => call<CharterVessel>(`/company/vessels/${id}`),
  createVessel: (b: SaveVesselBody) => call<CharterVessel>('/company/vessels', { method: 'POST', body: b }),
  updateVessel: (id: string, b: SaveVesselBody) => call<CharterVessel>(`/company/vessels/${id}`, { method: 'PATCH', body: b }),
  deactivateVessel: (id: string) => call<void>(`/company/vessels/${id}`, { method: 'DELETE' }),
  addImage: (id: string, file: File) => upload<CharterVessel>(`/company/vessels/${id}/images`, file),
  removeImage: (id: string, imageId: string) => call<void>(`/company/vessels/${id}/images/${imageId}`, { method: 'DELETE' }),
  addDocument: (id: string, file: File, docType: string, expiresOn: string) =>
    upload<CharterVessel>(`/company/vessels/${id}/documents`, file, { docType, expiresOn }),
  removeDocument: (id: string, docId: string) => call<void>(`/company/vessels/${id}/documents/${docId}`, { method: 'DELETE' }),
  messages: (qid: string) => call<CharterMessage[]>(`/company/quotations/${qid}/messages`),
  sendMessage: (qid: string, body: string) => call<CharterMessage>(`/company/quotations/${qid}/messages`, { method: 'POST', body: { body } }),
  windows: (id: string) => call<AvailabilityWindow[]>(`/company/vessels/${id}/availability`),
  addWindow: (id: string, from: string, to: string) =>
    call<AvailabilityWindow>(`/company/vessels/${id}/availability`, { method: 'POST', body: { from, to } }),
  removeWindow: (id: string, wid: string) => call<void>(`/company/vessels/${id}/availability/${wid}`, { method: 'DELETE' }),
  requests: () => call<PaginatedResponse<CharterRequest>>('/company/requests', { query: page(1, 50) }),
  request: (id: string) => call<CharterRequest>(`/company/requests/${id}`),
  quotations: (status?: string) => call<PaginatedResponse<CharterQuotation>>('/company/quotations', { query: { ...page(1, 50), status } }),
  quotation: (id: string) => call<CharterQuotation>(`/company/quotations/${id}`),
  submitQuotation: (id: string, b: { dailyRate: number; mobilizationCost: number; demobilizationCost: number; validityDays?: number; notes?: string }) =>
    call<CharterQuotation>(`/company/quotations/${id}/submit`, { method: 'POST', body: b }),
  declineQuotation: (id: string, reason?: string) => call<CharterQuotation>(`/company/quotations/${id}/decline`, { method: 'POST', body: { reason } }),
  bookings: () => call<PaginatedResponse<CharterBooking>>('/company/bookings', { query: page(1, 50) }),
  booking: (id: string) => call<CharterBooking>(`/company/bookings/${id}`),
  bookingAction: (id: string, action: 'confirm' | 'start' | 'complete' | 'cancel', reason?: string) =>
    call<CharterBooking>(`/company/bookings/${id}/${action}`, { method: 'POST', body: { reason } }),
};

/* ----------------------------------------------------------------- admin */

const adm = <T>(path: string, o: Omit<CallOptions, 'auth'> = {}) => call<T>(`/admin${path}`, { ...o, auth: 'admin' });

export const adminCharterApi = {
  stats: () => adm<CharterStats>('/stats'),
  companies: (p = 1, approvalStatus?: string) => adm<PaginatedResponse<CharterCompany>>('/companies', { query: { ...page(p), approvalStatus } }),
  approveCompany: (id: string) => adm<CharterCompany>(`/companies/${id}/approve`, { method: 'POST' }),
  rejectCompany: (id: string, reason: string) => adm<CharterCompany>(`/companies/${id}/reject`, { method: 'POST', body: { reason } }),
  vessels: (p = 1, approvalStatus?: string, status?: string) =>
    adm<PaginatedResponse<CharterVessel>>('/vessels', { query: { ...page(p), approvalStatus, status } }),
  approveVessel: (id: string) => adm<CharterVessel>(`/vessels/${id}/approve`, { method: 'POST' }),
  rejectVessel: (id: string) => adm<CharterVessel>(`/vessels/${id}/reject`, { method: 'POST' }),
  setVesselStatus: (id: string, status: string) => adm<CharterVessel>(`/vessels/${id}/status`, { method: 'POST', body: { status } }),
  requests: (p = 1, status?: string) => adm<PaginatedResponse<CharterRequest>>('/requests', { query: { ...page(p), status } }),
  request: (id: string) => adm<CharterRequest>(`/requests/${id}`),
  setRequestStatus: (id: string, status: string) => adm<CharterRequest>(`/requests/${id}/status`, { method: 'POST', body: { status } }),
  rematch: (id: string) => adm<CharterRequest>(`/requests/${id}/rematch`, { method: 'POST' }),
  matches: (requestId?: string) => adm<CharterMatch[]>('/matches', { query: { requestId, take: 100 } }),
  quotations: (p = 1, status?: string) => adm<PaginatedResponse<CharterQuotation>>('/quotations', { query: { ...page(p), status } }),
  bookings: (p = 1, status?: string) => adm<PaginatedResponse<CharterBooking>>('/bookings', { query: { ...page(p), status } }),
  bookingAction: (id: string, action: 'confirm' | 'start' | 'complete' | 'cancel', reason?: string) =>
    adm<CharterBooking>(`/bookings/${id}/${action}`, { method: 'POST', body: { reason } }),
};

/** Adds the other side (chartering or listing vessels) to the signed-in account. */
export async function addAccountType(body: { accountType: 'Client' | 'Company'; companyName?: string; projectField?: string; jobRole?: string }): Promise<void> {
  await call('/account-types', { prefix: '/api/auth', method: 'POST', body });
  // Roles are inside the access token, so a new one is needed right away.
  if (!(await refreshSession())) throw new SeasBrokerApiError('Done. Please sign in again to continue.', 401);
}
