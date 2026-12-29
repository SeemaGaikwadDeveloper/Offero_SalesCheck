import { useTranslation } from 'react-i18next';

/** Factual summary of the data Offero processes. The binding text comes from the operator. */
export function PrivacyPage() {
  const { t } = useTranslation();
  const items = t('legal.privacyItems', { returnObjects: true }) as string[];
  return (
    <article className="mx-auto flex max-w-2xl flex-col gap-4 rounded-3xl border border-line bg-white p-6 sm:p-8">
      <h1 className="font-display text-3xl font-semibold">{t('footer.privacy')}</h1>
      <p className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900">{t('legal.draft')}</p>
      <p>{t('legal.privacyIntro')}</p>
      <ul className="list-disc space-y-2 pl-5 text-ink-soft">
        {items.map((item) => <li key={item}>{item}</li>)}
      </ul>
      <p>{t('legal.privacyRights')}</p>
    </article>
  );
}

export function ImprintPage() {
  const { t } = useTranslation();
  return (
    <article className="mx-auto flex max-w-2xl flex-col gap-4 rounded-3xl border border-line bg-white p-6 sm:p-8">
      <h1 className="font-display text-3xl font-semibold">{t('footer.imprint')}</h1>
      <p className="text-ink-soft">{t('legal.imprintPending')}</p>
    </article>
  );
}
