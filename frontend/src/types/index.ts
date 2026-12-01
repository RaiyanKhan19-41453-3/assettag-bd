export type UserRole = 'SuperAdmin' | 'ITManager' | 'Employee'

export type AssetCategory = 'Laptop' | 'Monitor' | 'Phone' | 'Furniture' | 'Other'

export type AssetStatus = 'Available' | 'Assigned' | 'UnderMaintenance' | 'Retired' | 'Disposed'

export type MaintenanceStatus = 'Reported' | 'InProgress' | 'Resolved'

export type AuditCampaignStatus = 'Draft' | 'InProgress' | 'Completed' | 'Cancelled'

export type AuditItemStatus = 'Pending' | 'Found' | 'Missing' | 'Damaged'

export type AssetRequestStatus = 'Pending' | 'Approved' | 'Rejected' | 'Fulfilled'

export type NotificationType =
  | 'AssignmentDue'
  | 'WarrantyExpiry'
  | 'MaintenanceDue'
  | 'Audit'
  | 'System'
  | 'Request'

export type CustomFieldType = 'Text' | 'Number' | 'Date' | 'Boolean' | 'Select'

export type WebhookEvent =
  | 'AssetCreated'
  | 'AssetAssigned'
  | 'AssetReturned'
  | 'MaintenanceReported'
  | 'MaintenanceResolved'
  | 'AuditCompleted'

export type ReportFormat = 'xlsx' | 'csv'

/** Values are kept permissive: the backend DTO may expose either shape. */
export type CustomFieldValues =
  | Array<{ definitionId?: string; key?: string; name?: string; value?: string | null }>
  | Record<string, string | null>

export interface User {
  id: string
  fullName: string
  email: string
  role: UserRole
  department?: string | null
  departmentId?: string | null
  twoFactorEnabled?: boolean
  isActive?: boolean
  emailVerified?: boolean
  deactivatedAt?: string | null
}

export interface AuthResponse {
  token: string
  refreshToken: string
  expiresAt: string
  user: User
}

export interface RefreshRequest {
  refreshToken: string
}

export interface ForgotPasswordRequest {
  email: string
}

export interface ForgotPasswordResponse {
  message: string
  devToken?: string | null
}

export interface ResetPasswordRequest {
  email: string
  token: string
  newPassword: string
}

export interface Asset {
  id: string
  assetTag: string
  name: string
  category: AssetCategory
  serialNumber?: string | null
  purchaseDate: string
  warrantyExpiryDate?: string | null
  status: AssetStatus
  createdAt: string
  currentAssigneeName?: string | null
  assignedDate?: string | null
  qrCodeBase64?: string | null
  barcode?: string | null
  purchaseCost?: number | null
  vendorId?: string | null
  vendorName?: string | null
  locationId?: string | null
  locationName?: string | null
  departmentId?: string | null
  departmentName?: string | null
  usefulLifeMonths?: number | null
  disposedAt?: string | null
  disposalReason?: string | null
  dueDate?: string | null
  currentAssignmentDueDate?: string | null
  customFieldValues?: CustomFieldValues | null
}

export interface Assignment {
  id: string
  assetId: string
  assetTag: string
  assetName: string
  assignedToUserId: string
  assignedToUserName: string
  assignedByUserId: string
  assignedByUserName: string
  assignedDate: string
  returnedDate?: string | null
  conditionNotes?: string | null
  dueDate?: string | null
  handoverSignatureDataUrl?: string | null
  signedAt?: string | null
}

export interface MaintenanceLog {
  id: string
  assetId: string
  assetTag: string
  reportedByUserId: string
  reportedByName: string
  issueDescription: string
  status: MaintenanceStatus
  createdAt: string
  resolvedAt?: string | null
  scheduleId?: string | null
  dueDate?: string | null
}

export interface Activity {
  id: string
  type: 'Assignment' | 'Return' | 'Maintenance'
  description: string
  occurredAt: string
}

export interface DashboardSummary {
  totalAssets: number
  availableAssets: number
  assignedAssets: number
  underMaintenanceAssets: number
  retiredAssets: number
  activeAssignments: number
  openMaintenanceTickets: number
  recentActivity: Activity[]
  bookValue?: number | null
  disposedAssets?: number
}

export interface DashboardAlert {
  id: string
  type?: string
  title: string
  message?: string | null
  severity?: 'Info' | 'Warning' | 'Critical' | string
  assetId?: string | null
  dueDate?: string | null
  createdAt?: string
}

/** One month of activity returned by GET /dashboard/trends. */
export interface DashboardTrend {
  month: string
  assetsCreated: number
  assignments: number
  maintenanceTickets: number
}

export interface ApiErrorResponse {
  code?: string
  message?: string
  traceId?: string
  errors?: Record<string, string[]>
}

export interface LoginRequest {
  email: string
  password: string
  code?: string
}

export interface SignupCompanyRequest {
  companyName: string
  adminFullName: string
  adminEmail: string
  password: string
}

export interface RegisterRequest {
  fullName: string
  email: string
  password: string
  role: UserRole
  department?: string | null
  departmentId?: string | null
}

export interface CreateAssetRequest {
  assetTag?: string | null
  name: string
  category: AssetCategory
  serialNumber?: string | null
  purchaseDate: string
  warrantyExpiryDate?: string | null
  purchaseCost?: number | null
  vendorId?: string | null
  locationId?: string | null
  departmentId?: string | null
  barcode?: string | null
  usefulLifeMonths?: number | null
  customFieldValues?: CustomFieldValues | null
}

export interface UpdateAssetRequest extends CreateAssetRequest {
  status: AssetStatus
}

export interface AssignAssetRequest {
  assetId: string
  assignedToUserId: string
  conditionNotes?: string | null
  dueDate?: string | null
  signatureDataUrl?: string | null
}

export interface ReturnAssetRequest {
  assetId: string
  conditionNotes?: string | null
}

export interface TransferAssetRequest {
  toUserId: string
  conditionNotes?: string | null
  signatureDataUrl?: string | null
  dueDate?: string | null
}

export interface DisposeAssetRequest {
  reason: string
  disposedAt?: string | null
}

export interface CreateMaintenanceLogRequest {
  assetId: string
  issueDescription: string
}

export interface AssetFile {
  id: string
  assetId?: string
  fileName: string
  contentType?: string
  sizeBytes?: number
  kind?: string
  uploadedByUserId?: string
  uploadedAt?: string
  url?: string | null
}

export interface AuditEntry {
  id: string
  action: string
  entityType: string
  entityId?: string | null
  actor: string
  details?: string | null
  occurredAt: string
}

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface ImportAssetsResult {
  created: number
  skipped: number
  errors: string[]
  assets: Asset[]
}

export interface AssetFilters {
  category?: AssetCategory
  status?: AssetStatus
  search?: string
  locationId?: string
  departmentId?: string
  vendorId?: string
  minCost?: number
  maxCost?: number
  pageNumber?: number
  pageSize?: number
  sortBy?: string
  descending?: boolean
}

export interface Location {
  id: string
  name: string
  code?: string | null
  address?: string | null
  parentId?: string | null
  isActive?: boolean
}

export interface Department {
  id: string
  name: string
  code?: string | null
  isActive?: boolean
}

export interface Vendor {
  id: string
  name: string
  contactEmail?: string | null
  phone?: string | null
  address?: string | null
}

export interface NamedEntityRequest {
  name: string
  code?: string | null
  address?: string | null
  parentId?: string | null
  isActive?: boolean
  contactEmail?: string | null
  phone?: string | null
}

export interface CustomFieldDefinition {
  id: string
  name: string
  key: string
  fieldType: CustomFieldType
  optionsJson?: string | null
  isRequired?: boolean
  isActive?: boolean
  category?: AssetCategory | null
}

export interface CreateCustomFieldRequest {
  name: string
  key: string
  fieldType: CustomFieldType
  optionsJson?: string | null
  isRequired?: boolean
  isActive?: boolean
  category?: AssetCategory | null
}

export interface Notification {
  id: string
  title: string
  body: string
  type: NotificationType | string
  isRead: boolean
  createdAt: string
  userId?: string | null
  entityType?: string | null
  entityId?: string | null
}

export interface UnreadCount {
  count: number
}

export interface AuditCampaign {
  id: string
  name: string
  status: AuditCampaignStatus | string
  startedAt?: string | null
  completedAt?: string | null
  notes?: string | null
  createdByUserId?: string
  createdByName?: string | null
  totalItems?: number
  countedItems?: number
  missingItems?: number
  createdAt?: string
}

export interface AuditCampaignItem {
  id: string
  campaignId?: string
  assetId?: string
  assetTag?: string | null
  assetName?: string | null
  status: AuditItemStatus | string
  countedAt?: string | null
  countedByName?: string | null
  notes?: string | null
}

export interface AuditCampaignDetail extends AuditCampaign {
  items: AuditCampaignItem[]
}

export interface CountAssetRequest {
  assetTag: string
  status: AuditItemStatus
  notes?: string | null
}

export interface AssetRequest {
  id: string
  requestedByUserId?: string
  requestedByName?: string | null
  category?: AssetCategory | null
  description: string
  neededBy?: string | null
  status: AssetRequestStatus | string
  reviewedByUserId?: string | null
  reviewedAt?: string | null
  decisionNotes?: string | null
  createdAssetId?: string | null
  signatureDataUrl?: string | null
  createdAt?: string
}

export interface SubmitAssetRequest {
  category?: AssetCategory | null
  description: string
  neededBy?: string | null
  signatureDataUrl?: string | null
}

export interface DecisionRequest {
  decisionNotes?: string | null
}

export interface MaintenanceSchedule {
  id: string
  assetId: string
  assetTag?: string | null
  assetName?: string | null
  title: string
  intervalDays: number
  nextDueDate: string
  isActive?: boolean
  lastGeneratedAt?: string | null
}

export interface CreateMaintenanceScheduleRequest {
  assetId: string
  title: string
  intervalDays: number
  nextDueDate: string
  isActive?: boolean
}

export interface UpdateMaintenanceScheduleRequest extends Partial<CreateMaintenanceScheduleRequest> {}

export type ScheduledReportType = 'assets' | 'audit' | 'campaign'

export interface ScheduledReport {
  id: string
  name: string
  /** assets | audit | campaign */
  reportType: ScheduledReportType | string
  campaignId?: string | null
  format: ReportFormat
  recipientsCsv: string
  intervalDays: number
  nextRunAt: string
  isActive: boolean
  lastRunAt?: string | null
  lastError?: string | null
}

export interface CreateScheduledReportRequest {
  name: string
  reportType: ScheduledReportType
  campaignId?: string | null
  format: ReportFormat
  recipientsCsv: string
  intervalDays: number
  nextRunAt: string
  isActive?: boolean
}

export interface UpdateScheduledReportRequest extends Partial<CreateScheduledReportRequest> {}

export interface ApiKey {
  id: string
  name: string
  prefix?: string
  createdAt?: string
  revokedAt?: string | null
  lastUsedAt?: string | null
  createdByUserId?: string
}

export interface ApiKeyResult extends ApiKey {
  /** Only returned once, at creation time. */
  key?: string
}

export interface Webhook {
  id: string
  name: string
  url: string
  eventsCsv?: string
  isActive?: boolean
  secret?: string
  createdAt?: string
}

export interface WebhookDelivery {
  id: string
  webhookId?: string
  eventType: string
  payloadJson?: string | null
  statusCode?: number | null
  success: boolean
  attemptedAt?: string
}

export interface SavedView {
  id: string
  userId?: string
  name: string
  filtersJson: string
  isShared?: boolean
}

export interface TwoFactorEnrollResult {
  secret?: string
  qrCodeUri?: string | null
  qrCodeBase64?: string | null
  manualEntryKey?: string | null
  recoveryCodes?: string[]
}

export interface TwoFactorVerifyRequest {
  code: string
}

/** SLA escalation policies, delegated approvers and raised escalation levels. */
export type EscalationEntityType = 'Maintenance' | 'AssetRequest'
export type EscalationLevel = 'Warning' | 'Breach'

export interface EscalationPolicy {
  id: string
  name: string
  entityType: EscalationEntityType | string
  warningHours: number
  breachHours: number
  escalateToUserId: string
  isActive: boolean
}

export interface CreateEscalationPolicyRequest {
  name: string
  entityType: EscalationEntityType
  warningHours: number
  breachHours: number
  escalateToUserId: string
  isActive?: boolean
}

export interface Delegation {
  id: string
  fromUserId: string
  toUserId: string
  startsAt: string
  endsAt: string
  reason?: string | null
  isActive: boolean
}

export interface CreateDelegationRequest {
  /** Optional on the API: omitted values default to the signed-in user. */
  fromUserId?: string | null
  toUserId: string
  startsAt: string
  endsAt: string
  reason?: string | null
  isActive?: boolean
}

export interface Escalation {
  id: string
  entityType: EscalationEntityType | string
  entityId: string
  level: EscalationLevel | string
  notifiedUserId?: string | null
  createdAt: string
}

/** HRIS user import payload and the run record returned by the integration. */
export interface HrisSyncUserInput {
  email: string
  fullName: string
  role?: UserRole | string
  departmentName?: string | null
  active?: boolean
}

export interface HrisSyncRequest {
  users: HrisSyncUserInput[]
  deactivateMissing?: boolean
}

export interface HrisSyncRun {
  id: string
  startedAt: string
  finishedAt?: string | null
  created: number
  updated: number
  deactivated: number
  skipped: number
  /** The API normally returns an array; a raw JSON string is tolerated. */
  errors?: string[] | string | null
  status: string
}

/** Vendor-related records kept alongside an asset. */
export type WarrantyClaimStatus = 'Open' | 'Approved' | 'Rejected' | 'Resolved'
export type RepairStatus = 'InRepair' | 'Returned' | 'Unrepairable'

export interface WarrantyClaim {
  id: string
  assetId: string
  vendorId?: string | null
  claimNumber: string
  claimDate: string
  description: string
  status: WarrantyClaimStatus | string
  claimAmount?: number | null
  resolution?: string | null
  resolvedAt?: string | null
}

export interface CreateWarrantyClaimRequest {
  vendorId?: string | null
  claimNumber: string
  claimDate: string
  description: string
  status?: WarrantyClaimStatus
  claimAmount?: number | null
  resolution?: string | null
  resolvedAt?: string | null
}

export type UpdateWarrantyClaimRequest = Partial<CreateWarrantyClaimRequest>

export interface RepairRecord {
  id: string
  assetId: string
  vendorId?: string | null
  description: string
  sentDate: string
  returnedDate?: string | null
  cost?: number | null
  status: RepairStatus | string
}

export interface CreateRepairRecordRequest {
  vendorId?: string | null
  description: string
  sentDate: string
  returnedDate?: string | null
  cost?: number | null
  status?: RepairStatus
}

export type UpdateRepairRecordRequest = Partial<CreateRepairRecordRequest>

/** Supervised kiosk checkout (manager-operated, with optional photo proof). */
export interface KioskCheckoutRequest {
  assetTag: string
  userId: string
  photoDataUrl?: string | null
  notes?: string | null
}

export interface KioskCheckoutResult {
  transactionId: string
  assetTag: string
  assetName: string
  userName: string
  checkedOutAt: string
  printableHtml: string
}

export interface KioskTransaction {
  id: string
  assetId?: string | null
  assetTag: string
  assetName?: string | null
  userId?: string | null
  userName: string
  photoDataUrl?: string | null
  notes?: string | null
  checkedOutAt: string
  returnedAt?: string | null
}

/** Bulk asset operations and duplicate detection. */
export interface BulkAssetRequest {
  ids: string[]
}

export interface BulkUpdateRequest extends BulkAssetRequest {
  status?: AssetStatus
  locationId?: string | null
  departmentId?: string | null
  vendorId?: string | null
}

export interface BulkAssignRequest extends BulkAssetRequest {
  assignedToUserId: string
  dueDate?: string | null
}

export interface BulkOperationResult {
  succeeded: number
  failed: number
  errors: string[]
}

export interface DuplicateGroup {
  key: string
  value: string
  count: number
  assetIds: string[]
}

/** Privacy controls (SuperAdmin). */
export interface PrivacyExportData {
  [key: string]: unknown
}

export interface AnonymizeUserRequest {
  userId: string
}

export interface RetentionPolicy {
  id: string
  entityType: string
  retentionDays: number
  isActive: boolean
}

export interface CreateRetentionPolicyRequest {
  entityType: string
  retentionDays: number
  isActive?: boolean
}

export type UpdateRetentionPolicyRequest = Partial<CreateRetentionPolicyRequest>

/** Commercial plan limits and tenant branding (SuperAdmin).
 *  The backend DTO always includes an Id (Guid.Empty when no row exists yet). */
export interface TenantPlan {
  id: string
  planName: string
  maxUsers: number
  maxAssets: number
  monthlyPriceBdt: number
  isActive: boolean
}

export interface TenantBranding {
  id: string
  companyName: string
  logoDataUrl?: string | null
  primaryColor: string
  emailFooterHtml?: string | null
}
