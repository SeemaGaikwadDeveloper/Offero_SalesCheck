import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import { useAdminMutation, useAdminRetailers } from '../../api/admin';
import { isAdmin, useMe } from '../../api/auth';
import { ApiError } from '../../api/client';
import {
  type DataSourceDetail, type DataSourceInput, importsApi, useConnectors, useDataSource, useImportRuns,
} from '../../api/imports';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';
import { RunCounts, RunStatusBadge, RunTime } from './importUi';
import { buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, toNull } from './ui';

interface FormState {
  name: string;
  retailerId: string;
  connectorType: string;
  configuration: string;
  scheduleCron: string;
  isEnabled: boolean;
  autoPublish: boolean;
  expireWhenMissing: boolean;
  termsReviewed: boolean;
  termsNotes: string;
}

const fromSource = (s: DataSourceDetail): FormState => ({
  name: s.name,
  retailerId: s.retailerId,
  connectorType: s.connectorType,
  configuration: JSON.stringify(s.configuration, null, 2),
  scheduleCron: s.scheduleCron ?? '',
  isEnabled: s.isEnabled,
  autoPublish: s.autoPublish,
  expireWhenMissing: s.expireWhenMissing,
  termsReviewed: !!s.termsReviewedAt,
  termsNotes: s.termsNotes ?? '',
});

const emptyForm = (): FormState => ({
  name: '', retailerId: '', connectorType: '', configuration: '', scheduleCron: '0 */6 * * *',
  isEnabled: false, autoPublish: false, expireWhenMissing: true, termsReviewed: false, termsNotes: '',
});

/** Parses the configuration text; null when it is not a JSON object. */
export function parseConfiguration(text: string): Record<string, unknown> | null {
  try {
    const value: unknown = JSON.parse(text);
    return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}

export function DataSourceEditorPage() {
  const { id } = useParams();
  const isNew = !id;
  const source = useDataSource(id);

  if (!isNew && source.isPending) return <LoadingState />;
  if (!isNew && source.error instanceof ApiError && source.error.status === 404) return <NotFoundPage />;
  if (!isNew && (source.isError || !source.data)) return <ErrorState onRetry={() => void source.refetch()} />;

  return <DataSourceEditor key={source.data?.updatedAt ?? 'new'} source={source.data} />;
}

function DataSourceEditor({ source }: { source?: DataSourceDetail }) {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const navigate = useNavigate();
  const { data: me } = useMe();
  const admin = isAdmin(me);
  const [form, setForm] = useState<FormState>(() => (source ? fromSource(source) : emptyForm()));
  const [configError, setConfigError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);

  const retailers = useAdminRetailers();
  const connectors = useConnectors();
  const runs = useImportRuns({ dataSourceId: source?.id, pageSize: 10 }, !!source);
  const save = useAdminMutation(importsApi.saveDataSource);
  const remove = useAdminMutation(importsApi.deleteDataSource);
  const run = useAdminMutation(importsApi.runDataSource);

  const errors = fieldErrors(save.error);
  const saveError = save.error && Object.keys(errors).length === 0 ? problemMessage(save.error, t('common.error')) : null;
  const connector = connectors.data?.find((c) => c.type === form.connectorType);
  const needsReview = connector?.capabilities.includes('requiresTermsReview') ?? false;
  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm((f) => ({ ...f, [key]: value }));

  const chooseConnector = (type: string) => {
    const chosen = connectors.data?.find((c) => c.type === type);
    setForm((f) => ({
      ...f,
      connectorType: type,
      // A new source starts from the connector's example configuration.
      configuration: f.configuration.trim() === '' && chosen ? JSON.stringify(chosen.exampleConfiguration, null, 2) : f.configuration,
    }));
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const configuration = parseConfiguration(form.configuration || '{}');
    if (!configuration) {
      setConfigError(t('admin.imports.form.configInvalid'));
      return;
    }
    setConfigError(null);
    const input: DataSourceInput = {
      name: form.name.trim(),
      connectorType: form.connectorType,
      retailerId: form.retailerId,
      configuration,
      scheduleCron: toNull(form.scheduleCron),
      isEnabled: form.isEnabled,
      autoPublish: form.autoPublish,
      expireWhenMissing: form.expireWhenMissing,
      termsReviewed: form.termsReviewed,
      termsNotes: toNull(form.termsNotes),
    };
    save.mutate({ id: source?.id, input }, {
      onSuccess: (saved) => { if (!source) void navigate(`/admin/data-sources/${saved.id}`, { replace: true }); },
    });
  };

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center gap-3">
        <Link to="/admin/data-sources" className="text-sm text-ink-soft hover:underline">← {t('admin.nav.dataSources')}</Link>
      </div>
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="font-display text-3xl font-semibold">{source ? source.name : t('admin.imports.newSource')}</h1>
        {source?.isSample && <SampleBadge />}
      </div>

      {source && !source.complianceOk && (
        <p role="alert" className="rounded-xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900">{t('admin.imports.complianceMissing')}</p>
      )}
      {!admin && <p className="text-sm text-ink-soft">{t('admin.imports.readOnly')}</p>}

      <form onSubmit={submit} noValidate>
        <fieldset disabled={!admin} className="flex flex-col gap-6">
          <Panel title={t('admin.imports.form.source')}>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field id="ds-name" label={t('admin.imports.form.name')} error={errors.name}>
                <input id="ds-name" className={inputClass} value={form.name} aria-invalid={!!errors.name}
                  onChange={(e) => set('name', e.target.value)} />
              </Field>
              <Field id="ds-retailer" label={t('admin.imports.form.retailer')} error={errors.retailerid}>
                <select id="ds-retailer" className={inputClass} value={form.retailerId} aria-invalid={!!errors.retailerid}
                  onChange={(e) => set('retailerId', e.target.value)}>
                  <option value="">{t('admin.choose')}</option>
                  {retailers.data?.map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
                </select>
              </Field>
              <Field id="ds-connector" label={t('admin.imports.form.connector')} error={errors.connectortype}>
                <select id="ds-connector" className={inputClass} value={form.connectorType} aria-invalid={!!errors.connectortype}
                  onChange={(e) => chooseConnector(e.target.value)}>
                  <option value="">{t('admin.choose')}</option>
                  {connectors.data?.map((c) => <option key={c.type} value={c.type}>{c.displayName}</option>)}
                </select>
              </Field>
              <Field id="ds-cron" label={t('admin.imports.form.schedule')} error={errors.schedulecron} hint={t('admin.imports.form.scheduleHint')}>
                <input id="ds-cron" className={`${inputClass} font-mono`} value={form.scheduleCron} aria-invalid={!!errors.schedulecron}
                  onChange={(e) => set('scheduleCron', e.target.value)} placeholder="0 */6 * * *" />
              </Field>
            </div>
            <Field id="ds-config" label={t('admin.imports.form.configuration')} error={configError ?? errors.configuration}
              hint={t('admin.imports.form.configurationHint')}>
              <textarea id="ds-config" rows={10} spellCheck={false} className={`${inputClass} font-mono text-xs`} value={form.configuration}
                aria-invalid={!!(configError ?? errors.configuration)} onChange={(e) => set('configuration', e.target.value)} />
            </Field>
          </Panel>

          <Panel title={t('admin.imports.form.behaviour')}>
            <div className="flex flex-col gap-3 text-sm">
              <label className="flex items-start gap-2">
                <input type="checkbox" checked={form.isEnabled} onChange={(e) => set('isEnabled', e.target.checked)} />
                <span>{t('admin.imports.form.enabled')}</span>
              </label>
              {errors.termsreviewed && <p role="alert" className="text-xs font-medium text-coral-dark">{errors.termsreviewed}</p>}
              <label className="flex items-start gap-2">
                <input type="checkbox" checked={form.autoPublish} onChange={(e) => set('autoPublish', e.target.checked)} />
                <span>{t('admin.imports.form.autoPublish')}<span className="block text-xs text-ink-soft">{t('admin.imports.form.autoPublishHint')}</span></span>
              </label>
              <label className="flex items-start gap-2">
                <input type="checkbox" checked={form.expireWhenMissing} onChange={(e) => set('expireWhenMissing', e.target.checked)} />
                <span>{t('admin.imports.form.expireWhenMissing')}</span>
              </label>
            </div>
          </Panel>

          <Panel title={t('admin.imports.form.compliance')}>
            <p className="text-sm text-ink-soft">{needsReview ? t('admin.imports.form.complianceNeeded') : t('admin.imports.form.complianceHint')}</p>
            <label className="flex items-start gap-2 text-sm">
              <input type="checkbox" checked={form.termsReviewed} onChange={(e) => set('termsReviewed', e.target.checked)} />
              <span>{t('admin.imports.form.termsReviewed')}</span>
            </label>
            {source?.termsReviewedAt && (
              <p className="text-xs text-ink-soft">
                {t('admin.imports.form.reviewedBy', { who: source.termsReviewedByEmail ?? '—', date: formatDate(source.termsReviewedAt, locale, true) })}
              </p>
            )}
            <Field id="ds-notes" label={t('admin.imports.form.termsNotes')} error={errors.termsnotes}>
              <textarea id="ds-notes" rows={3} className={inputClass} value={form.termsNotes} aria-invalid={!!errors.termsnotes}
                onChange={(e) => set('termsNotes', e.target.value)} />
            </Field>
          </Panel>

          {saveError && <p role="alert" className="text-sm font-medium text-coral-dark">{saveError}</p>}
          {save.isSuccess && <p role="status" className="text-sm font-medium text-emerald-800">{t('admin.imports.saved')}</p>}

          {admin && (
            <div className="flex flex-wrap gap-2">
              <button type="submit" className={buttonPrimary} disabled={save.isPending}>{t('admin.save')}</button>
              {source && (
                <button type="button" className={buttonSecondary} disabled={run.isPending}
                  onClick={() => run.mutate(source.id, { onSuccess: (r) => { if (r.runId) void navigate(`/admin/import-runs/${r.runId}`); } })}>
                  {t('admin.imports.runNow')}
                </button>
              )}
              {source && !confirmDelete && (
                <button type="button" className={buttonDanger} onClick={() => setConfirmDelete(true)}>{t('admin.delete')}</button>
              )}
              {source && confirmDelete && (
                <button type="button" className={buttonDanger} disabled={remove.isPending}
                  onClick={() => remove.mutate(source.id, { onSuccess: () => void navigate('/admin/data-sources') })}>
                  {t('admin.imports.confirmDelete')}
                </button>
              )}
            </div>
          )}
          {run.error && <p role="alert" className="text-sm font-medium text-coral-dark">{problemMessage(run.error, t('admin.imports.runFailed'))}</p>}
          {run.isSuccess && !run.data.runId && <p role="status" className="text-sm font-medium text-emerald-800">{t('admin.imports.runQueued')}</p>}
        </fieldset>
      </form>

      {source && (
        <Panel title={t('admin.imports.recentRuns')}>
          {runs.data && runs.data.items.length === 0 ? (
            <p className="text-sm text-ink-soft">{t('admin.imports.noRuns')}</p>
          ) : (
            <ul className="divide-y divide-line">
              {runs.data?.items.map((r) => (
                <li key={r.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                  <div className="flex flex-col">
                    <Link to={`/admin/import-runs/${r.id}`} className="text-sm font-medium hover:underline"><RunTime run={r} locale={locale} /></Link>
                    <RunCounts run={r} />
                  </div>
                  <RunStatusBadge status={r.status} />
                </li>
              ))}
            </ul>
          )}
        </Panel>
      )}
    </div>
  );
}
