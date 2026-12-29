import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';

interface Props {
  titleKey: string;
  phase: number;
}

export function ComingSoonPage({ titleKey, phase }: Props) {
  const { t } = useTranslation();

  return (
    <section className="rounded-3xl border border-dashed border-line bg-white px-6 py-12 text-center">
      <h1 className="font-display text-3xl font-semibold">{t(titleKey)}</h1>
      <p className="mt-3 text-ink-soft">{t('comingSoon.body', { phase })}</p>
      <Link to="/" className="mt-6 inline-block text-coral-dark underline-offset-4 hover:underline">
        {t('comingSoon.back')}
      </Link>
    </section>
  );
}
