export interface ApiError {
  message: string;
  status: number;
  data: Record<string, unknown>;
}

export interface PaginatedResponse<T> {
  page: number;
  perPage: number;
  totalItems: number;
  totalPages: number;
  items: T[];
}

export interface PocketBaseRecord {
  id: string;
  collectionId: string;
  collectionName: string;
  created: string;
  updated: string;
}

export interface SuperuserAuthResponse {
  token: string;
  record: PocketBaseRecord & {
    email: string;
    verified: boolean;
  };
}

export interface UserAuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
  user: {
    id: string;
    email: string;
    verified: boolean;
    roles: string[];
    created: string;
    updated: string;
  };
}

export interface QuoteRequest {
  cargoType: string;
  weight: number;
  departurePort: string;
  departureTime: string;
  arrivalPort: string;
  arrivalTime: string;
  dimensions: string;
  additionalInfo?: string;
  fname: string;
  lname: string;
  email: string;
  phoneNumber: string;
}

/** Tags embedded in additionalInfo so admin can tell which public form was used. */
export type PublicServiceTag =
  | 'Cargo Brokerage'
  | 'Ship Brokerage'
  | 'Customs Clearance'
  | 'Contact';

export function withServiceTag(tag: PublicServiceTag, notes?: string): string {
  const body = notes?.trim() ?? '';
  return body ? `[${tag}] ${body}` : `[${tag}]`;
}

export interface ChatTokenResponse {
  token: string;
  chatId: string;
}

export interface ChatRecord extends PocketBaseRecord {
  name: string;
}

export interface MessageRecord extends PocketBaseRecord {
  chatId: string;
  content: string;
  isAdmin: boolean;
}

export interface AnonymousMessageBody {
  token: string;
  chatId: string;
  content: string;
}

export interface AdminMessageBody {
  chatId: string;
  content: string;
}

export type CargoStatus = 'Draft' | 'Open' | 'Matched' | 'Closed' | 'Cancelled';

export interface CargoListingRecord extends PocketBaseRecord {
  customer: string;
  cargoType: string;
  weight: number;
  dimensions: string;
  departurePort: string;
  departureTime: string;
  arrivalPort: string;
  arrivalTime: string;
  requestedQuote?: string;
  customerName?: string;
  referenceNumber?: string;
  status: CargoStatus;
  priority: number;
  additionalInfo?: string;
}

export interface PromoteFromQuoteBody {
  requestedQuoteId: string;
  referenceNumber?: string;
  status?: CargoStatus;
  priority?: number;
  /** Corrections made before promoting; anything left out keeps the request's value. */
  cargoType?: string;
  weight?: number;
  dimensions?: string;
  departurePort?: string;
  departureTime?: string;
  arrivalPort?: string;
  arrivalTime?: string;
  additionalInfo?: string;
}

export type VesselStatus = 'Active' | 'Inactive' | 'Maintenance';

export interface VesselRecord extends PocketBaseRecord {
  name: string;
  imoNumber: string;
  vesselType: string;
  dwt: number;
  teuCapacity?: number | null;
  lengthOverall: number;
  beam: number;
  draft: number;
  currentPort: string;
  flagCountry: string;
  status: VesselStatus;
  customer?: string;
  notes?: string;
  /** The Ship Brokerage request this vessel was added from, if any. */
  requestedQuote?: string;
  /** Container ships only: has reefer plugs, so refrigerated cargo can be matched to it. */
  reeferPlugs?: boolean;
}

export interface PromoteToVesselResult {
  vessel: VesselRecord;
  availability: VesselAvailabilityRecord | null;
  availabilityNote?: string | null;
  cancelledCargoListingReference?: string | null;
}

export interface VesselAvailabilityRecord extends PocketBaseRecord {
  vesselId: string;
  availableFrom: string;
  availableTo: string;
  openPort: string;
  destinationPort: string;
  isActive?: boolean;
  /** Ordered port calls; the first is the vessel's next port. Empty for windows made before routes. */
  routeStops?: RouteStopValue[];
}

export type MatchStatus =
  | 'Proposed'
  | 'PendingApproval'
  | 'Approved'
  | 'Rejected'
  | 'Expired'
  | 'Cancelled'
  | 'Completed';

export type MatchSource = 'Automatic' | 'Manual';

export interface MatchRecord extends PocketBaseRecord {
  cargoListingId: string;
  vesselId: string;
  /** Sent by the API with every match so the admin sees names instead of ids. */
  cargoReference?: string | null;
  cargoType?: string | null;
  cargoRoute?: string | null;
  customerName?: string | null;
  vesselName?: string | null;
  vesselType?: string | null;
  vesselDwt?: number | null;
  vesselImo?: string | null;
  score: number;
  status: MatchStatus;
  source: MatchSource;
  matchReason: string;
  scoreBreakdown?: string;
  expiresAt?: string;
  chatId?: string;
  rowVersion?: string;
  approvedBy?: string;
  approvedAt?: string;
}

export interface MatchingRuleRecord extends PocketBaseRecord {
  name: string;
  criterion: string;
  weight: number;
  isActive: boolean;
  configuration?: string;
}

export interface RunMatchingBody {
  cargoListingId?: string;
  vesselId?: string;
}

export interface RunMatchingResponse {
  matchesCreated: number;
  matchesSkipped: number;
  items: MatchRecord[];
}

export interface ManualMatchBody {
  cargoListingId: string;
  vesselId: string;
  score: number;
  matchReason: string;
}

export interface MatchActionBody {
  reason?: string;
  rowVersion?: string;
}

export type NotificationType =
  | 'MatchPendingApproval'
  | 'MatchApproved'
  | 'MatchRejected'
  | 'MatchCancelled'
  | 'MatchCompleted'
  | 'CharterChatMessage'
  | 'NewChatMessage'
  | 'CharterRequestSubmitted'
  | 'CharterMatchFound'
  | 'CharterQuotationRequested'
  | 'CharterCounterOffer'
  | 'CharterQuotationSubmitted'
  | 'CharterQuotationAccepted'
  | 'CharterQuotationRejected'
  | 'CharterQuotationDeclined'
  | 'CharterBookingConfirmed'
  | 'CharterBookingStarted'
  | 'CharterBookingCompleted'
  | 'CharterBookingCancelled'
  | 'CharterRequestUpdated'
  | 'CharterApprovalChanged'
  | 'SystemNotification';

export type NotificationStatus = 'Unread' | 'Read' | 'Archived';

export interface NotificationRecord {
  id: string;
  userId: string;
  title: string;
  message: string;
  notificationType: NotificationType;
  status: NotificationStatus;
  createdAt: string;
  readAt: string | null;
  payload: string;
}

// ── Dynamic Form Builder ──

export type FormFieldType =
  | 'Text'
  | 'Textarea'
  | 'Number'
  | 'Decimal'
  | 'Date'
  | 'DateTime'
  | 'Time'
  | 'Email'
  | 'Phone'
  | 'Select'
  | 'MultiSelect'
  | 'Radio'
  | 'Checkbox'
  | 'Toggle'
  | 'File'
  | 'MultiFile'
  | 'Port'
  | 'Route';

/** One port call on a vessel's route, in sailing order. `eta` is a date or datetime-local string. */
export interface RouteStopValue {
  port: string;
  eta: string;
}

export type FormFieldWidth = 'Full' | 'Half' | 'Third';

export type FormConditionOperator =
  | 'Equals'
  | 'NotEquals'
  | 'Contains'
  | 'GreaterThan'
  | 'GreaterThanOrEqual'
  | 'LessThan'
  | 'LessThanOrEqual'
  | 'IsEmpty'
  | 'IsNotEmpty'
  | 'In'
  | 'NotIn';

export type FormConditionCombinator = 'AND' | 'OR';

export type FormVersionStatus = 'Draft' | 'Published' | 'Archived';

export interface FormFieldOption {
  value: string;
  label: string;
  order: number;
}

export interface FormFieldValidation {
  minLength?: number | null;
  maxLength?: number | null;
  min?: number | null;
  max?: number | null;
  pattern?: string | null;
  digitsOnly?: boolean | null;
  noPastDates?: boolean | null;
  afterField?: string | null;
  wholeNumber?: boolean | null;
  allowNegative?: boolean | null;
  noFutureYear?: boolean | null;
  fixedPrefix?: string | null;
  fileMaxSizeMB?: number | null;
  allowedExtensions?: string[] | null;
  minSelections?: number | null;
  maxSelections?: number | null;
}

export interface FormFieldCondition {
  sourceFieldKey: string;
  operator: FormConditionOperator;
  value?: string | null;
}

export interface FormField {
  key: string;
  label: string;
  type: FormFieldType;
  placeholder?: string | null;
  helpText?: string | null;
  required: boolean;
  visible: boolean;
  order: number;
  width: FormFieldWidth;
  isSystemField: boolean;
  systemFieldKey?: string | null;
  defaultValue?: string | null;
  options: FormFieldOption[];
  validation?: FormFieldValidation | null;
  conditionCombinator?: FormConditionCombinator | null;
  conditions: FormFieldCondition[];
}

export interface FormSection {
  key: string;
  label: string;
  order: number;
  visible: boolean;
  fields: FormField[];
}

export interface FormSchema {
  formKey: string;
  versionNumber: number;
  status: FormVersionStatus;
  sections: FormSection[];
}

export interface FormSummary {
  key: string;
  name: string;
  description?: string | null;
  publishedVersionNumber?: number | null;
  publishedAt?: string | null;
  draftVersionNumber?: number | null;
  hasUnpublishedDraft: boolean;
}

export interface SubmitFormResponse {
  submissionId: string;
  requestedQuoteId?: string | null;
  /** What the customer uses, with their email, to follow the request on the tracking page. */
  trackingNumber?: string | null;
}

export interface TrackingStep {
  key: string;
  label: string;
  done: boolean;
  current: boolean;
}

/** A customer's view of their request on the public tracking page. */
export interface RequestTracking {
  trackingNumber: string;
  service: string;
  submittedAt: string;
  type?: string | null;
  departurePort?: string | null;
  arrivalPort?: string | null;
  status: string;
  statusLabel: string;
  statusDetail: string;
  steps: TrackingStep[];
  /** True while the customer can still change the answers they gave (the team hasn't accepted it yet). */
  canEdit: boolean;
  cargoReference?: string | null;
  vesselName?: string | null;
}

export interface ChatEvent {
  action: string;
  record: ChatRecord;
}

export interface MessageEvent {
  action: string;
  record: MessageRecord;
}

export interface NotificationEvent {
  action: string;
  record: NotificationRecord;
}

/** A customer's own request, ready to edit in the form it was registered with. */
export interface RequestEditForm {
  trackingNumber: string;
  schema: FormSchema;
  /** Current answers by field key: strings, booleans (checkboxes), string lists (multi-select) or a route. */
  values: Record<string, string | boolean | string[] | RouteStopValue[] | null>;
  /** Files already attached; they stay as they are when the request is edited. */
  files: { fieldKey: string; fileName: string; sizeBytes: number }[];
}
