import { MasterDataPage } from '../components/common/MasterDataPage'
import { useAuth } from '../context/AuthContext'
import {
  useCreateLocation,
  useDeleteLocation,
  useLocations,
  useUpdateLocation
} from '../hooks/useLocations'

export function LocationsPage() {
  const { data, isLoading, isError, refetch } = useLocations()
  const create = useCreateLocation()
  const update = useUpdateLocation()
  const remove = useDeleteLocation()
  const { hasRole } = useAuth()

  return (
    <MasterDataPage
      titleKey="pages.locations.title"
      subtitleKey="pages.locations.subtitle"
      kind="location"
      items={data}
      parents={data}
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
