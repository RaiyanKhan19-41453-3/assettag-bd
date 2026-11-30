import { api } from './api'
import type { HrisSyncRequest, HrisSyncRun } from '../types'

export const hrisService = {
  sync: async (data: HrisSyncRequest): Promise<HrisSyncRun> =>
    (await api.post<HrisSyncRun>('/integrations/hris/sync', data)).data,

  runs: async (): Promise<HrisSyncRun[]> =>
    (await api.get<HrisSyncRun[]>('/integrations/hris/runs')).data
}
