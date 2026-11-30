import type { AuditItemStatus } from '../types'

export interface QueuedCount {
  id: string
  campaignId: string
  assetTag: string
  status: AuditItemStatus
  notes?: string | null
  queuedAt: string
}

const QUEUE_KEY = 'assettagbd.offlineCounts'

export function readOfflineCounts(): QueuedCount[] {
  try {
    const raw = localStorage.getItem(QUEUE_KEY)
    if (!raw) return []
    const parsed: unknown = JSON.parse(raw)
    return Array.isArray(parsed) ? (parsed as QueuedCount[]) : []
  } catch {
    return []
  }
}

export function enqueueCount(item: Omit<QueuedCount, 'id' | 'queuedAt'>): void {
  const queue = readOfflineCounts()
  queue.push({ ...item, id: `${Date.now()}-${Math.random().toString(36).slice(2)}`, queuedAt: new Date().toISOString() })
  localStorage.setItem(QUEUE_KEY, JSON.stringify(queue))
}

export function removeCount(id: string): void {
  localStorage.setItem(QUEUE_KEY, JSON.stringify(readOfflineCounts().filter((item) => item.id !== id)))
}
