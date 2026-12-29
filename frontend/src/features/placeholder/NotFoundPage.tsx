import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';

export function NotFoundPage() {
  const { t } = useTranslation();

  return (
    <section className="py-12 text-center">
      <h1 className="font-display text-3xl font-semibold">{t('notFound.title')}</h1>
      <p className="mt-3 text-ink-soft">{t('notFound.body')}</p>
      <Link to="/" className="mt-6 inline-block text-coral-dark hover:underline">{t('comingSoon.back')}</Link>
    </section>
  );
}
