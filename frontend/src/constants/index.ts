import type {
  AssetCategory,
  AssetRequestStatus,
  AssetStatus,
  AuditCampaignStatus,
  AuditItemStatus,
  CustomFieldType,
  NotificationType,
  UserRole
} from '../types'

export const CAMPAIGN_STATUS_LABELS: Record<AuditCampaignStatus, string> = {
  Draft: 'Draft',
  InProgress: 'In progress',
  Completed: 'Completed',
  Cancelled: 'Cancelled'
}

export const AUDIT_ITEM_STATUS_LABELS: Record<AuditItemStatus, string> = {
  Pending: 'Pending',
  Found: 'Found',
  Missing: 'Missing',
  Damaged: 'Damaged'
}

export const REQUEST_STATUS_LABELS: Record<AssetRequestStatus, string> = {
  Pending: 'Pending',
  Approved: 'Approved',
  Rejected: 'Rejected',
  Fulfilled: 'Fulfilled'
}

export const NOTIFICATION_TYPE_LABELS: Record<NotificationType, string> = {
  AssignmentDue: 'Assignment due',
  WarrantyExpiry: 'Warranty expiry',
  MaintenanceDue: 'Maintenance due',
  Audit: 'Audit',
  System: 'System',
  Request: 'Request'
}

export const CUSTOM_FIELD_TYPE_LABELS: Record<CustomFieldType, string> = {
  Text: 'Text',
  Number: 'Number',
  Date: 'Date',
  Boolean: 'Boolean',
  Select: 'Select'
}

export const ASSET_CATEGORIES: AssetCategory[] = [
  'Laptop',
  'Monitor',
  'Phone',
  'Furniture',
  'Other'
]

export const ASSET_STATUSES: AssetStatus[] = [
  'Available',
  'Assigned',
  'UnderMaintenance',
  'Retired',
  'Disposed'
]

export const USER_ROLES: UserRole[] = ['SuperAdmin', 'ITManager', 'Employee']

export const CATEGORY_LABELS: Record<AssetCategory, string> = {
  Laptop: 'Laptop',
  Monitor: 'Monitor',
  Phone: 'Phone',
  Furniture: 'Furniture',
  Other: 'Other'
}

export const STATUS_LABELS: Record<AssetStatus, string> = {
  Available: 'Available',
  Assigned: 'Assigned',
  UnderMaintenance: 'Under maintenance',
  Retired: 'Retired',
  Disposed: 'Disposed'
}

export const ROLE_LABELS: Record<UserRole, string> = {
  SuperAdmin: 'Super Admin',
  ITManager: 'IT Manager',
  Employee: 'Employee'
}

export const CAMPAIGN_STATUSES: AuditCampaignStatus[] = ['Draft', 'InProgress', 'Completed', 'Cancelled']
export const AUDIT_ITEM_STATUSES: AuditItemStatus[] = ['Pending', 'Found', 'Missing', 'Damaged']
export const REQUEST_STATUSES: AssetRequestStatus[] = ['Pending', 'Approved', 'Rejected', 'Fulfilled']
export const NOTIFICATION_TYPES: NotificationType[] = [
  'AssignmentDue',
  'WarrantyExpiry',
  'MaintenanceDue',
  'Audit',
  'System',
  'Request'
]
export const CUSTOM_FIELD_TYPES: CustomFieldType[] = ['Text', 'Number', 'Date', 'Boolean', 'Select']

/** i18n keys mirror these values, e.g. `status.Disposed`, `category.Laptop`. */
export function categoryKey(category: AssetCategory): string {
  return `category.${category}`
}

export function statusKey(status: AssetStatus): string {
  return `status.${status}`
}

/** Date inputs require yyyy-MM-dd; API accepts date-only strings and normalises to UTC. */
export function toDateInputValue(iso?: string | null): string {
  if (!iso) return ''
  return iso.slice(0, 10)
}
