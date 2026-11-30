import { MasterDataPage } from '../components/common/MasterDataPage'
import { useAuth } from '../context/AuthContext'
import {
  useCreateDepartment,
  useDeleteDepartment,
  useDepartments,
  useUpdateDepartment
} from '../hooks/useDepartments'

export function DepartmentsPage() {
  const { data, isLoading, isError, refetch } = useDepartments()
  const create = useCreateDepartment()
  const update = useUpdateDepartment()
  const remove = useDeleteDepartment()
  const { hasRole } = useAuth()

  return (
    <MasterDataPage
      titleKey="pages.departments.title"
      subtitleKey="pages.departments.subtitle"
      kind="department"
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
