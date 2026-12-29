import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { ApiStatus } from './ApiStatus';

export function Footer() {
  const { t } = useTranslation();

  return (
    <footer className="border-t border-line bg-white/60">
      <div className="mx-auto flex max-w-6xl flex-col gap-3 px-4 py-6 text-sm sm:flex-row sm:items-center sm:justify-between sm:px-6">
        <div className="max-w-md text-ink-soft">
          <p>{t('footer.noInventedData')}</p>
          <p className="mt-1 text-xs">{t('footer.osm')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-4">
          <Link to="/privacy" className="hover:underline">{t('footer.privacy')}</Link>
          <Link to="/imprint" className="hover:underline">{t('footer.imprint')}</Link>
          <Link to="/login" className="hover:underline">{t('footer.staffLogin')}</Link>
          <ApiStatus />
        </div>
      </div>
    </footer>
  );
}
