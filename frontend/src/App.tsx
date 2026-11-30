import { lazy, Suspense } from 'react'
import type { ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { ProtectedRoute } from './components/auth/ProtectedRoute'
import { LoadingSpinner } from './components/common/LoadingSpinner'
import { AppLayout } from './components/layout/AppLayout'
import { useAuth } from './context/AuthContext'
import { AdminSettingsPage } from './pages/AdminSettingsPage'
import { ApiKeysPage } from './pages/ApiKeysPage'
import { AssetDetailPage } from './pages/AssetDetailPage'
import { AssetRequestsPage } from './pages/AssetRequestsPage'
import { AuditCampaignDetailPage } from './pages/AuditCampaignDetailPage'
import { AuditCampaignsPage } from './pages/AuditCampaignsPage'
import { AuditPage } from './pages/AuditPage'
import { AssetsPage } from './pages/AssetsPage'
import { CustomFieldsPage } from './pages/CustomFieldsPage'
import { DashboardPage } from './pages/DashboardPage'
import { DepartmentsPage } from './pages/DepartmentsPage'
import { DuplicatesPage } from './pages/DuplicatesPage'
import { EscalationsPage } from './pages/EscalationsPage'
import { HrisSyncPage } from './pages/HrisSyncPage'
import { ForgotPasswordPage } from './pages/ForgotPasswordPage'
import { KioskPage } from './pages/KioskPage'
import { LabelsPage } from './pages/LabelsPage'
import { LocationsPage } from './pages/LocationsPage'
import { LoginPage } from './pages/LoginPage'
import { MaintenanceCalendarPage } from './pages/MaintenanceCalendarPage'
import { MaintenanceSchedulesPage } from './pages/MaintenanceSchedulesPage'
import { MyAssetsPage } from './pages/MyAssetsPage'
import { NotificationsPage } from './pages/NotificationsPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { PrivacyPage } from './pages/PrivacyPage'
import { PrivacySettingsPage } from './pages/PrivacySettingsPage'
import { ReportsPage } from './pages/ReportsPage'
import { ResetPasswordPage } from './pages/ResetPasswordPage'
import { SavedViewsPage } from './pages/SavedViewsPage'
import { ScheduledReportsPage } from './pages/ScheduledReportsPage'
import { SecuritySettingsPage } from './pages/SecuritySettingsPage'
import { SignupCompanyPage } from './pages/SignupCompanyPage'
import { TeamPage } from './pages/TeamPage'
import { TermsPage } from './pages/TermsPage'
import { VendorsPage } from './pages/VendorsPage'
import { WebhooksPage } from './pages/WebhooksPage'

// html5-qrcode is large and only needed on the scanner route.
const ScannerPage = lazy(() =>
  import('./pages/ScannerPage').then((module) => ({ default: module.ScannerPage }))
)

function SessionGate({ children }: { children: ReactNode }) {
  const { user, isLoading } = useAuth()

  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center">
        <LoadingSpinner size="lg" label="Restoring your session…" />
      </div>
    )
  }

  // Keep this consistent with LoginPage's post-login navigation, otherwise
  // the gate overrides it and employees land on the manager dashboard route.
  const target = user?.role === 'Employee' ? '/my-assets' : '/dashboard'
  return user ? <Navigate to={target} replace /> : children
}

function LoginRoute() {
  return <SessionGate><LoginPage /></SessionGate>
}

function SignupRoute() {
  return <SessionGate><SignupCompanyPage /></SessionGate>
}

// Employees see their own assets instead of the organisation-wide dashboard.
function DashboardRoute() {
  const { hasRole } = useAuth()
  return hasRole('SuperAdmin', 'ITManager') ? <DashboardPage /> : <MyAssetsPage />
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginRoute />} />
      <Route path="/signup" element={<SignupRoute />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route path="/privacy" element={<PrivacyPage />} />
      <Route path="/terms" element={<TermsPage />} />

      <Route element={<ProtectedRoute />}>
        <Route element={<AppLayout />}>
          <Route index element={<Navigate to="/dashboard" replace />} />
          <Route path="/dashboard" element={<DashboardRoute />} />
          <Route path="/assets" element={<AssetsPage />} />
          <Route path="/my-assets" element={<MyAssetsPage />} />
          <Route path="/assets/:id" element={<AssetDetailPage />} />
          <Route path="/labels" element={<LabelsPage />} />

          {/* Available to every signed-in user. */}
          <Route path="/notifications" element={<NotificationsPage />} />
          <Route path="/asset-requests" element={<AssetRequestsPage />} />
          <Route path="/saved-views" element={<SavedViewsPage />} />
          <Route path="/security" element={<SecuritySettingsPage />} />

          <Route element={<ProtectedRoute allowedRoles={['ITManager', 'SuperAdmin']} />}>
            <Route
              path="/scan"
              element={
                <Suspense fallback={<div className="card flex min-h-64 items-center justify-center"><LoadingSpinner label="Loading scanner…" /></div>}>
                  <ScannerPage />
                </Suspense>
              }
            />
            <Route path="/kiosk" element={<KioskPage />} />
            <Route path="/duplicates" element={<DuplicatesPage />} />
            <Route path="/audit" element={<AuditPage />} />
            <Route path="/audit-campaigns" element={<AuditCampaignsPage />} />
            <Route path="/audit-campaigns/:id" element={<AuditCampaignDetailPage />} />
            <Route path="/locations" element={<LocationsPage />} />
            <Route path="/departments" element={<DepartmentsPage />} />
            <Route path="/vendors" element={<VendorsPage />} />
            <Route path="/maintenance-schedules" element={<MaintenanceSchedulesPage />} />
            <Route path="/maintenance-calendar" element={<MaintenanceCalendarPage />} />
            <Route path="/reports" element={<ReportsPage />} />
            <Route path="/scheduled-reports" element={<ScheduledReportsPage />} />
            <Route path="/escalations" element={<EscalationsPage />} />
          </Route>

          <Route element={<ProtectedRoute allowedRoles={['SuperAdmin']} />}>
            <Route path="/team" element={<TeamPage />} />
            <Route path="/custom-fields" element={<CustomFieldsPage />} />
            <Route path="/api-keys" element={<ApiKeysPage />} />
            <Route path="/webhooks" element={<WebhooksPage />} />
            <Route path="/hris-sync" element={<HrisSyncPage />} />
            <Route path="/privacy-settings" element={<PrivacySettingsPage />} />
            <Route path="/admin-settings" element={<AdminSettingsPage />} />
          </Route>

          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  )
}
