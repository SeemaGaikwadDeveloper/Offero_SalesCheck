import { useTranslation } from 'react-i18next';
import { supportedLanguages } from '../i18n';

export function LanguageSwitcher() {
  const { i18n, t } = useTranslation();
  const current = i18n.resolvedLanguage;

  return (
    <div role="group" aria-label={t('a11y.language')} className="flex rounded-full border border-line bg-white p-0.5 text-xs font-semibold">
      {supportedLanguages.map((lng) => (
        <button
          key={lng}
          type="button"
          onClick={() => void i18n.changeLanguage(lng)}
          aria-pressed={current === lng}
          className={`rounded-full px-2.5 py-1 uppercase transition-colors ${
            current === lng ? 'bg-ink text-white' : 'text-ink-soft hover:text-ink'
          }`}
        >
          {lng}
        </button>
      ))}
    </div>
  );
}
