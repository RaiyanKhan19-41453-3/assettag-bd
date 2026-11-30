import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { assetsService } from '../services/assets.service'
import { queryKeys } from '../services/queryKeys'
import type {
  Asset,
  AssetFilters,
  CreateAssetRequest,
  DisposeAssetRequest,
  ImportAssetsResult,
  TransferAssetRequest,
  UpdateAssetRequest
} from '../types'

export function useAssets(filters: AssetFilters = {}, enabled = true) {
  return useQuery({
    queryKey: queryKeys.assets.list(filters),
    queryFn: () => assetsService.list(filters),
    enabled
  })
}

export function useAdvancedAssets(filters: AssetFilters = {}, enabled = true) {
  return useQuery({
    queryKey: queryKeys.assets.advanced(filters),
    queryFn: () => assetsService.advanced(filters),
    enabled
  })
}

export function useAsset(id: string | undefined) {
  return useQuery({
    queryKey: queryKeys.assets.detail(id ?? ''),
    queryFn: () => assetsService.getById(id!),
    enabled: Boolean(id)
  })
}

export function useAssetByTag(tag: string | null) {
  return useQuery({
    queryKey: queryKeys.assets.byTag(tag ?? ''),
    queryFn: () => assetsService.getByTag(tag!),
    enabled: Boolean(tag),
    retry: false
  })
}

/** Shared by every mutation that can change asset state or counts. */
export function useInvalidateAssets() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
    void queryClient.invalidateQueries({ queryKey: queryKeys.notifications.all })
  }
}

export function useCreateAsset() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (data: CreateAssetRequest) => assetsService.create(data),
    onSuccess: (asset: Asset) => {
      invalidate()
      toast.success(`Asset ${asset.assetTag} created`)
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateAsset() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateAssetRequest }) => assetsService.update(id, data),
    onSuccess: () => {
      invalidate()
      toast.success('Asset updated')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useImportAssets() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (file: File) => assetsService.import(file),
    onSuccess: (result: ImportAssetsResult) => {
      invalidate()
      toast.success(`Imported ${result.created} asset${result.created === 1 ? '' : 's'}`)
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteAsset() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (id: string) => assetsService.remove(id),
    onSuccess: () => {
      invalidate()
      toast.success('Asset deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useTransferAsset() {
  const invalidate = useInvalidateAssets()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: TransferAssetRequest }) => assetsService.transfer(id, data),
    onSuccess: () => {
      invalidate()
      void queryClient.invalidateQueries({ queryKey: queryKeys.assignments.all })
      toast.success('Asset transferred')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDisposeAsset() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: DisposeAssetRequest }) => assetsService.dispose(id, data),
    onSuccess: () => {
      invalidate()
      toast.success('Asset disposed')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useAssetFiles(assetId: string | undefined) {
  return useQuery({
    queryKey: queryKeys.assets.files(assetId ?? ''),
    queryFn: () => assetsService.listFiles(assetId!),
    enabled: Boolean(assetId)
  })
}

export function useUploadAssetFile(assetId: string) {
  const queryClient = useQueryClient()
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: ({ file, kind }: { file: File; kind?: string }) => assetsService.uploadFile(assetId, file, kind),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.assets.files(assetId) })
      invalidate()
      toast.success('File uploaded')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteAssetFile(assetId: string) {
  const queryClient = useQueryClient()
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (fileId: string) => assetsService.removeFile(assetId, fileId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.assets.files(assetId) })
      invalidate()
      toast.success('File removed')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
