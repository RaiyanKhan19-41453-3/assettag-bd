import { api } from './api'
import type { KioskCheckoutRequest, KioskCheckoutResult, KioskTransaction } from '../types'

export const kioskService = {
  checkout: async (data: KioskCheckoutRequest): Promise<KioskCheckoutResult> =>
    (await api.post<KioskCheckoutResult>('/kiosk/checkout', data)).data,

  transactions: async (): Promise<KioskTransaction[]> =>
    (await api.get<KioskTransaction[]>('/kiosk/transactions')).data,

  returnAsset: async (id: string): Promise<void> => {
    await api.post(`/kiosk/${encodeURIComponent(id)}/return`)
  }
}
