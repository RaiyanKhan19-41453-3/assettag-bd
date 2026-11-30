import { MasterDataPage } from '../components/common/MasterDataPage'
import { useAuth } from '../context/AuthContext'
import { useCreateVendor, useDeleteVendor, useUpdateVendor, useVendors } from '../hooks/useVendors'

export function VendorsPage() {
  const { data, isLoading, isError, refetch } = useVendors()
  const create = useCreateVendor()
  const update = useUpdateVendor()
  const remove = useDeleteVendor()
  const { hasRole } = useAuth()

  return (
    <MasterDataPage
      titleKey="pages.vendors.title"
      subtitleKey="pages.vendors.subtitle"
      kind="vendor"
      items={data}
      isLoading={isLoading}
      isError={isError}
      onRetry={() => void refetch()}
      canManage={hasRole('ITManager', 'SuperAdmin')}
      busy={create.isPending || update.isPending || remove.isPending}
      onCreate={async (form) => { await create.mutateAsync(form) }}
      onUpdate={async (id, form) => { await update.mutateAsync({ id, data: form }) }}
      onDelete={async (id) => { await remove.mutateAsync(id) }}
    />
  )
}
