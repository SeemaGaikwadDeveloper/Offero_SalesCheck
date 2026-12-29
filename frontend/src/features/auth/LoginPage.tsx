import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router';
import { accountApi } from '../../api/account';
import { isStaff, type Me, useLogin, useMe } from '../../api/auth';
import { ApiError } from '../../api/client';
import { useSystemInfo } from '../../api/system';
import { buttonPrimary, buttonSecondary, Field, inputClass } from '../admin/ui';

/** Only allow returning to paths inside the app (no open redirects). */
export const safeReturn = (value: string | null, fallback: string) =>
  value && value.startsWith('/') && !value.startsWith('//') ? value : fallback;

/**
 * Seeded only in Development; the hint is shown only there. Passwords are never in the code:
 * scripts/setup-dev.sh generates them per machine and prints them (they are in .env).
 */
const devAccounts = [
  { role: 'Admin', email: 'admin@offero.local', env: 'STAFF_ADMIN_PASSWORD' },
  { role: 'Editor', email: 'editor@offero.local', env: 'STAFF_EDITOR_PASSWORD' },
] as const;

const home = (me: Me) => (isStaff(me) ? '/admin' : '/account');

export function LoginPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const me = useMe();
  const login = useLogin();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [resent, setResent] = useState(false);
  const system = useSystemInfo();

  if (me.data) return <Navigate to={safeReturn(params.get('returnTo'), home(me.data))} replace />;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    setResent(false);
    login.mutate({ email, password }, {
      onSuccess: (user) => void navigate(safeReturn(params.get('returnTo'), home(user)), { replace: true }),
    });
  };

  const notConfirmed = login.error instanceof ApiError && login.error.status === 403;
  const error =
    login.error instanceof ApiError
      ? login.error.status === 423
        ? t('auth.lockedOut')
        : login.error.status === 401
          ? t('auth.invalid')
          : notConfirmed
            ? t('auth.notConfirmed')
            : t('common.error')
      : login.error
        ? t('common.error')
        : null;

  return (
    <section className="mx-auto flex w-full max-w-sm flex-col gap-5 rounded-3xl border border-line bg-white p-6 sm:p-8">
      <div>
        <h1 className="font-display text-2xl font-semibold">{t('auth.title')}</h1>
        <p className="mt-1 text-sm text-ink-soft">{t('auth.subtitle')}</p>
      </div>
      <form onSubmit={submit} className="flex flex-col gap-4" noValidate>
        <Field id="login-email" label={t('auth.email')}>
          <input id="login-email" type="email" autoComplete="username" required value={email}
            onChange={(e) => setEmail(e.target.value)} className={inputClass} />
        </Field>
        <Field id="login-password" label={t('auth.password')}>
          <input id="login-password" type="password" autoComplete="current-password" required value={password}
            onChange={(e) => setPassword(e.target.value)} className={inputClass} />
        </Field>
        {error && <p role="alert" className="text-sm font-medium text-coral-dark">{error}</p>}
        {notConfirmed && !resent && (
          <button type="button" className={buttonSecondary}
            onClick={() => void accountApi.resendConfirmation(email).then(() => setResent(true))}>
            {t('auth.resend')}
          </button>
        )}
        {resent && <p role="status" className="text-sm text-emerald-800">{t('auth.resent')}</p>}
        <button type="submit" disabled={login.isPending || !email || !password} className={buttonPrimary}>
          {login.isPending ? t('common.loading') : t('auth.submit')}
        </button>
      </form>
      {system.data?.environment === 'Development' && (
        <div className="rounded-xl border border-dashed border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
          <p className="font-semibold">{t('auth.devAccounts')}</p>
          <ul className="mt-1 flex flex-col gap-1">
            {devAccounts.map((account) => (
              <li key={account.email}>
                <button type="button" className="text-left hover:underline" onClick={() => setEmail(account.email)}>
                  {t(`admin.role.${account.role}`)}: <span className="font-mono">{account.email}</span>
                </button>
                <span className="text-xs"> · {t('auth.devPassword', { name: account.env })}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      <div className="flex flex-col gap-1 text-sm">
        <Link to="/forgot-password" className="text-coral-dark hover:underline">{t('auth.forgot')}</Link>
        <span className="text-ink-soft">
          {t('auth.noAccount')} <Link to="/register" className="font-semibold text-coral-dark hover:underline">{t('auth.register')}</Link>
        </span>
      </div>
    </section>
  );
}
