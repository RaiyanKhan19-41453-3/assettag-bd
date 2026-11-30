import { useTranslation } from 'react-i18next'
import { LegalPageLayout } from '../components/layout/LegalPageLayout'

export function PrivacyPage() {
  const { t } = useTranslation()

  return (
    <LegalPageLayout
      title={t('legal.privacy.title')}
      intro={t('legal.privacy.intro')}
      backLabel={t('legal.backToLogin')}
      sections={[
        { title: t('legal.privacy.collectedTitle'), body: t('legal.privacy.collected') },
        { title: t('legal.privacy.useTitle'), body: t('legal.privacy.use') },
        { title: t('legal.privacy.sharingTitle'), body: t('legal.privacy.sharing') },
        { title: t('legal.privacy.retentionTitle'), body: t('legal.privacy.retention') },
        { title: t('legal.privacy.rightsTitle'), body: t('legal.privacy.rights') },
        { title: t('legal.privacy.contactTitle'), body: t('legal.privacy.contact') }
      ]}
    />
  )
}
