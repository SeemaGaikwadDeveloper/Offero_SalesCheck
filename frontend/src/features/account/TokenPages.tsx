import { useMutation } from '@tanstack/react-query';
import { type FormEvent, type ReactNode, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { accountApi, useSignedIn, useUnsubscribeInfo } from '../../api/account';
import { LoadingState } from '../../components/ui/States';
import { buttonPrimary, Field, fieldErrors, inputClass, problemMessage } from '../admin/ui';

function Card({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="mx-auto flex w-full max-w-md flex-col gap-4 rounded-3xl border border-line bg-white p-6 sm:p-8">
      <h1 className="font-display text-2xl font-semibold">{title}</h1>
      {children}
    </section>
  );
}

/** Runs a link's action once on load (StrictMode renders effects twice in development). */
function useOnce(action: () => void, ready: boolean) {
  const done = useRef(false);
  useEffect(() => {
    if (ready && !done.current) {
      done.current = true;
      action();
    }
  }, [action, ready]);
}

/** /account/confirm?userId=…&token=… from the registration e-mail. */
export function ConfirmEmailPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const signedIn = useSignedIn();
  const userId = params.get('userId');
  const token = params.get('token');
  const confirm = useMutation({
    mutationFn: accountApi.confirmEmail,
    onSuccess: (me) => {
      signedIn(me);
      void navigate('/account?welcome=1', { replace: true });
    },
  });
  useOnce(() => confirm.mutate({ userId: userId!, token: token! }), !!userId && !!token);

  if (!userId || !token || confirm.isError) {
    return (
      <Card title={t('confirm.failedTitle')}>
        <p className="text-ink-soft">{t('confirm.failed')}</p>
        <Link to="/login" className="font-semibold text-coral-dark hover:underline">{t('auth.submit')}</Link>
      </Card>
    );
  }
  return <Card title={t('confirm.title')}><LoadingState /></Card>;
}

export function ForgotPasswordPage() {
  const { t } = useTranslation();
  const [email, setEmail] = useState('');
  const forgot = useMutation({ mutationFn: accountApi.forgotPassword });

  if (forgot.isSuccess) {
    return <Card title={t('forgot.title')}><p className="text-ink-soft">{t('forgot.sent')}</p></Card>;
  }
  return (
    <Card title={t('forgot.title')}>
      <p className="text-sm text-ink-soft">{t('forgot.hint')}</p>
      <form className="flex flex-col gap-4" noValidate onSubmit={(e: FormEvent) => { e.preventDefault(); forgot.mutate(email.trim()); }}>
        <Field id="forgot-email" label={t('auth.email')}>
          <input id="forgot-email" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className={inputClass} />
        </Field>
        {forgot.error && <p role="alert" className="text-sm text-coral-dark">{problemMessage(forgot.error, t('common.error'))}</p>}
        <button type="submit" className={buttonPrimary} disabled={!email || forgot.isPending}>{t('forgot.submit')}</button>
      </form>
    </Card>
  );
}

/** /reset-password?userId=…&token=… from the reset e-mail. */
export function ResetPasswordPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const [password, setPassword] = useState('');
  const reset = useMutation({ mutationFn: accountApi.resetPassword });
  const errors = fieldErrors(reset.error);
  const userId = params.get('userId');
  const token = params.get('token');

  if (reset.isSuccess) {
    return (
      <Card title={t('reset.doneTitle')}>
        <p className="text-ink-soft">{t('reset.done')}</p>
        <Link to="/login" className="font-semibold text-coral-dark hover:underline">{t('auth.submit')}</Link>
      </Card>
    );
  }
  if (!userId || !token || errors.token) {
    return <Card title={t('reset.title')}><p className="text-ink-soft">{t('reset.invalid')}</p><Link to="/forgot-password" className="text-coral-dark hover:underline">{t('auth.forgot')}</Link></Card>;
  }
  return (
    <Card title={t('reset.title')}>
      <form className="flex flex-col gap-4" noValidate
        onSubmit={(e: FormEvent) => { e.preventDefault(); reset.mutate({ userId, token, newPassword: password }); }}>
        <Field id="reset-password" label={t('reset.newPassword')} error={errors.newpassword} hint={t('register.passwordHint')}>
          <input id="reset-password" type="password" autoComplete="new-password" value={password} aria-invalid={!!errors.newpassword}
            onChange={(e) => setPassword(e.target.value)} className={inputClass} />
        </Field>
        <button type="submit" className={buttonPrimary} disabled={!password || reset.isPending}>{t('reset.submit')}</button>
      </form>
    </Card>
  );
}

/** /alerts/confirm?token=… from the double opt-in e-mail. */
export function OptInConfirmPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const token = params.get('token');
  const confirm = useMutation({ mutationFn: accountApi.confirmOptIn });
  useOnce(() => confirm.mutate(token!), !!token);

  if (!token || confirm.isError) {
    return <Card title={t('optin.failedTitle')}><p className="text-ink-soft">{t('optin.failed')}</p><Link to="/account#alerts" className="text-coral-dark hover:underline">{t('optin.toSettings')}</Link></Card>;
  }
  if (confirm.isSuccess) {
    return <Card title={t('optin.doneTitle')}><p className="text-ink-soft">{t('optin.done')}</p><Link to="/account#alerts" className="font-semibold text-coral-dark hover:underline">{t('optin.toSettings')}</Link></Card>;
  }
  return <Card title={t('optin.title')}><LoadingState /></Card>;
}

/** /unsubscribe?token=… from the footer of an alert e-mail. Needs a click (mail scanners open links). */
export function UnsubscribePage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const token = params.get('token');
  const info = useUnsubscribeInfo(token);
  const unsubscribe = useMutation({ mutationFn: accountApi.unsubscribe });

  if (!token || info.isError) {
    return <Card title={t('unsubscribe.title')}><p className="text-ink-soft">{t('unsubscribe.invalid')}</p></Card>;
  }
  if (info.isPending) return <Card title={t('unsubscribe.title')}><LoadingState /></Card>;
  if (unsubscribe.isSuccess || !info.data.subscribed) {
    return (
      <Card title={t('unsubscribe.doneTitle')}>
        <p className="text-ink-soft">{t('unsubscribe.done', { email: info.data.maskedEmail })}</p>
        <Link to="/account#alerts" className="text-coral-dark hover:underline">{t('unsubscribe.resubscribe')}</Link>
      </Card>
    );
  }
  return (
    <Card title={t('unsubscribe.title')}>
      <p className="text-ink-soft">{t('unsubscribe.question', { email: info.data.maskedEmail })}</p>
      {unsubscribe.error && <p role="alert" className="text-sm text-coral-dark">{problemMessage(unsubscribe.error, t('common.error'))}</p>}
      <button type="button" className={buttonPrimary} disabled={unsubscribe.isPending} onClick={() => unsubscribe.mutate(token)}>
        {t('unsubscribe.submit')}
      </button>
    </Card>
  );
}
