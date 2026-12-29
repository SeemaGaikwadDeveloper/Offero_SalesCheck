import { useTranslation } from 'react-i18next';
import type { ImportItemOutcome, ImportRunListItem, ImportRunStatus } from '../../api/imports';
import { formatDate } from '../../lib/format';

const runStyles: Record<ImportRunStatus, string> = {
  running: 'bg-sky-100 text-sky-900',
  succeeded: 'bg-emerald-100 text-emerald-900',
  partial: 'bg-amber-100 text-amber-900',
  failed: 'bg-coral/15 text-coral-dark',
};

export function RunStatusBadge({ status }: { status: ImportRunStatus }) {
  const { t } = useTranslation();
  return (
    <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${runStyles[status]}`}>
      {t(`admin.imports.runStatus.${status}`)}
    </span>
  );
}

const outcomeStyles: Record<ImportItemOutcome, string> = {
  created: 'bg-emerald-100 text-emerald-900',
  updated: 'bg-sky-100 text-sky-900',
  unchanged: 'bg-ink/5 text-ink-soft',
  duplicate: 'bg-amber-100 text-amber-900',
  skipped: 'bg-ink/5 text-ink-soft',
  failed: 'bg-coral/15 text-coral-dark',
};

export function OutcomeBadge({ outcome }: { outcome: ImportItemOutcome }) {
  const { t } = useTranslation();
  return (
    <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${outcomeStyles[outcome]}`}>
      {t(`admin.imports.outcome.${outcome}`)}
    </span>
  );
}

/** "3 new · 1 updated · 2 expired" – only the non-zero counts. */
export function RunCounts({ run }: { run: ImportRunListItem }) {
  const { t } = useTranslation();
  const parts: [string, number][] = [
    ['created', run.itemsCreated],
    ['updated', run.itemsUpdated],
    ['unchanged', run.itemsUnchanged],
    ['duplicate', run.itemsDuplicate],
    ['skipped', run.itemsSkipped],
    ['failed', run.itemsFailed],
    ['expired', run.salesExpired],
  ];
  const shown = parts.filter(([, n]) => n > 0);
  if (shown.length === 0) return <span className="text-xs text-ink-soft">{t('admin.imports.noItems')}</span>;
  return (
    <span className="text-xs text-ink-soft">
      {shown.map(([key, n]) => t(`admin.imports.count.${key}`, { count: n })).join(' · ')}
    </span>
  );
}

export function RunTime({ run, locale }: { run: ImportRunListItem; locale: string }) {
  const { t } = useTranslation();
  return (
    <span className="text-xs text-ink-soft">
      {formatDate(run.startedAt, locale, true)} · {t(`admin.imports.trigger.${run.trigger}`)}
    </span>
  );
}
