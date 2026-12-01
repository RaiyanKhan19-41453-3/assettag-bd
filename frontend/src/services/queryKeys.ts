import type { AssetFilters } from '../types'

/** Centralised query keys make cache invalidation predictable. */
export const queryKeys = {
  auth: {
    me: ['auth', 'me'] as const
  },
  assets: {
    all: ['assets'] as const,
    mine: ['assets', 'mine'] as const,
    list: (filters: AssetFilters) => ['assets', 'list', filters] as const,
    advanced: (filters: AssetFilters) => ['assets', 'advanced', filters] as const,
    detail: (id: string) => ['assets', 'detail', id] as const,
    byTag: (tag: string) => ['assets', 'tag', tag] as const,
    byTags: (tags: string[]) => ['assets', 'byTags', [...tags].sort()] as const,
    files: (id: string) => ['assets', 'files', id] as const,
    duplicates: ['assets', 'duplicates'] as const
  },
  assignments: {
    all: ['assignments'] as const,
    history: (assetId: string) => ['assignments', 'history', assetId] as const
  },
  maintenance: {
    all: ['maintenance'] as const,
    byAsset: (assetId: string) => ['maintenance', 'asset', assetId] as const
  },
  maintenanceSchedules: {
    all: ['maintenance-schedules'] as const,
    list: (page?: number) => ['maintenance-schedules', 'list', page ?? 1] as const
  },
  dashboard: {
    all: ['dashboard'] as const,
    summary: ['dashboard', 'summary'] as const,
    alerts: ['dashboard', 'alerts'] as const,
    trends: (months: number) => ['dashboard', 'trends', months] as const
  },
  users: {
    all: ['users'] as const,
    list: (role?: string, includeInactive = false) =>
      ['users', 'list', role ?? 'all', includeInactive] as const,
    paged: (role?: string, includeInactive = false, pageNumber = 1, pageSize = 100) =>
      ['users', 'paged', role ?? 'all', includeInactive, pageNumber, pageSize] as const
  },
  audit: {
    all: ['audit'] as const,
    list: (pageNumber: number, pageSize: number) => ['audit', 'list', pageNumber, pageSize] as const
  },
  locations: {
    all: ['locations'] as const,
    list: () => ['locations', 'list'] as const
  },
  departments: {
    all: ['departments'] as const,
    list: () => ['departments', 'list'] as const
  },
  vendors: {
    all: ['vendors'] as const,
    list: () => ['vendors', 'list'] as const
  },
  customFields: {
    all: ['custom-fields'] as const,
    list: () => ['custom-fields', 'list'] as const
  },
  notifications: {
    all: ['notifications'] as const,
    list: () => ['notifications', 'list'] as const,
    unreadCount: () => ['notifications', 'unread-count'] as const
  },
  auditCampaigns: {
    all: ['audit-campaigns'] as const,
    list: () => ['audit-campaigns', 'list'] as const,
    detail: (id: string) => ['audit-campaigns', 'detail', id] as const
  },
  assetRequests: {
    all: ['asset-requests'] as const,
    list: () => ['asset-requests', 'list'] as const
  },
  reports: {
    all: ['reports'] as const
  },
  scheduledReports: {
    all: ['scheduled-reports'] as const,
    list: () => ['scheduled-reports', 'list'] as const
  },
  apiKeys: {
    all: ['api-keys'] as const,
    list: () => ['api-keys', 'list'] as const
  },
  webhooks: {
    all: ['webhooks'] as const,
    list: () => ['webhooks', 'list'] as const,
    deliveries: (id: string) => ['webhooks', 'deliveries', id] as const
  },
  savedViews: {
    all: ['saved-views'] as const,
    list: () => ['saved-views', 'list'] as const
  },
  twoFactor: {
    all: ['two-factor'] as const,
    status: () => ['two-factor', 'status'] as const
  },
  escalationPolicies: {
    all: ['escalation-policies'] as const,
    list: () => ['escalation-policies', 'list'] as const
  },
  delegations: {
    all: ['delegations'] as const,
    list: () => ['delegations', 'list'] as const
  },
  escalations: {
    all: ['escalations'] as const,
    list: () => ['escalations', 'list'] as const
  },
  hrisSync: {
    all: ['hris-sync'] as const,
    runs: () => ['hris-sync', 'runs'] as const
  },
  warrantyClaims: {
    all: ['warranty-claims'] as const,
    byAsset: (assetId: string) => ['warranty-claims', 'asset', assetId] as const
  },
  repairs: {
    all: ['repair-records'] as const,
    byAsset: (assetId: string) => ['repair-records', 'asset', assetId] as const
  },
  kiosk: {
    all: ['kiosk'] as const,
    transactions: ['kiosk', 'transactions'] as const
  },
  privacy: {
    all: ['privacy'] as const,
    retentionPolicies: ['privacy', 'retention-policies'] as const
  },
  adminSettings: {
    all: ['admin-settings'] as const,
    plan: ['admin-settings', 'plan'] as const,
    branding: ['admin-settings', 'branding'] as const
  }
}
