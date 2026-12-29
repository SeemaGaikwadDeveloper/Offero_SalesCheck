import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';

/** Keeps <html lang> and the page title in sync with the active language. */
export function useDocumentLanguage() {
  const { i18n, t } = useTranslation();

  useEffect(() => {
    document.documentElement.lang = i18n.resolvedLanguage ?? 'de';
    document.title = `${t('brand.name')} – ${t('brand.tagline')}`;
  }, [i18n.resolvedLanguage, t]);
}
