import { useTranslation } from 'react-i18next';
import { Chip } from './Chip';

/** Marks fictional development data so it can never be mistaken for a real offer. */
export function SampleBadge() {
  const { t } = useTranslation();
  return (
    <span title={t('common.sampleNotice')}>
      <Chip tone="warning">{t('common.sample')}</Chip>
    </span>
  );
}
