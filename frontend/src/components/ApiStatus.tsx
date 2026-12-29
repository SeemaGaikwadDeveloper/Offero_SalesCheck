import { useTranslation } from 'react-i18next';
import { useSystemInfo } from '../api/system';

export function ApiStatus() {
  const { t } = useTranslation();
  const { data, isPending, isError } = useSystemInfo();

  const [dot, label]: [string, string] = isPending
    ? ['bg-ink-soft', t('apiStatus.checking')]
    : isError || !data
      ? ['bg-coral', t('apiStatus.offline')]
      : ['bg-mint', t('apiStatus.online', { version: data.version, environment: data.environment })];

  return (
    <p className="inline-flex items-center gap-2 text-xs text-ink-soft" role="status">
      <span aria-hidden className={`h-2 w-2 rounded-full ${dot}`} />
      {label}
    </p>
  );
}
