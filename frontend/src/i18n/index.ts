import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import { bn } from './locales/bn'
import { en } from './locales/en'

export const LANGUAGE_KEY = 'assettagbd.language'

function initialLanguage(): string {
  try {
    return localStorage.getItem(LANGUAGE_KEY) ?? 'en'
  } catch {
    return 'en'
  }
}

void i18n.use(initReactI18next).init({
  resources: {
    en: { translation: en },
    bn: { translation: bn }
  },
  lng: initialLanguage(),
  fallbackLng: 'en',
  interpolation: { escapeValue: false }
})

export default i18n
