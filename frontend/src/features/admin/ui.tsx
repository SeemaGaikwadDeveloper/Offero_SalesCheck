import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiError } from '../../api/client';
import type { SaleStatus } from '../../api/admin';

/** Server-side field errors from a validation problem, keyed case-insensitively. */
export function fieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || !error.problem?.errors) return {};
  return Object.fromEntries(
    Object.entries(error.problem.errors).map(([key, messages]) => [key.split('[')[0]!.toLowerCase(), messages[0] ?? '']),
  );
}

export function problemMessage(error: unknown, fallback: string): string | null {
  if (!error) return null;
  if (error instanceof ApiError) return error.problem?.detail ?? error.problem?.title ?? fallback;
  return fallback;
}

export const inputClass = 'w-full rounded-lg border border-line bg-white px-3 py-2 text-sm aria-invalid:border-coral';

interface FieldProps {
  id: string;
  label: string;
  error?: string;
  hint?: string;
  children: ReactNode;
}

export function Field({ id, label, error, hint, children }: FieldProps) {
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="text-xs font-semibold text-ink-soft">{label}</label>
      {children}
      {hint && !error && <p className="text-xs text-ink-soft">{hint}</p>}
      {error && <p id={`${id}-error`} role="alert" className="text-xs font-medium text-coral-dark">{error}</p>}
    </div>
  );
}

const statusStyles: Record<SaleStatus, string> = {
  draft: 'bg-ink/10 text-ink',
  pendingReview: 'bg-amber-100 text-amber-900',
  published: 'bg-emerald-100 text-emerald-900',
  rejected: 'bg-coral/15 text-coral-dark',
  expired: 'bg-ink/5 text-ink-soft',
  removed: 'bg-ink/5 text-ink-soft line-through',
};

export function StatusBadge({ status }: { status: SaleStatus }) {
  const { t } = useTranslation();
  return (
    <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold ${statusStyles[status]}`}>
      {t(`admin.status.${status}`)}
    </span>
  );
}

export function Panel({ title, actions, children }: { title: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-4 rounded-2xl border border-line bg-white p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-display text-lg font-semibold">{title}</h2>
        {actions}
      </div>
      {children}
    </section>
  );
}

export const buttonPrimary = 'rounded-full bg-ink px-4 py-2 text-sm font-semibold text-white hover:bg-ink-soft disabled:opacity-50';
export const buttonSecondary = 'rounded-full border border-line bg-white px-4 py-2 text-sm font-semibold hover:border-ink disabled:opacity-50';
export const buttonDanger = 'rounded-full border border-coral/50 px-4 py-2 text-sm font-semibold text-coral-dark hover:bg-coral/10 disabled:opacity-50';

export const toNull = (value: string) => (value.trim() === '' ? null : value.trim());
export const toNumberOrNull = (value: string) => (value.trim() === '' ? null : Number(value));
