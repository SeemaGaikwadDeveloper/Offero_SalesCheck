import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, useLocation } from 'react-router';
import { isAdmin, isStaff, useMe } from '../../api/auth';
import { EmptyState, LoadingState } from '../../components/ui/States';

/** Redirects anonymous visitors to the login page; shows "no access" to signed-in non-staff users. */
export function RequireStaff({ adminOnly = false, children }: { adminOnly?: boolean; children: ReactNode }) {
  const { t } = useTranslation();
  const location = useLocation();
  const me = useMe();

  if (me.isPending) return <LoadingState />;
  if (!me.data) {
    const returnTo = encodeURIComponent(location.pathname + location.search);
    return <Navigate to={`/login?returnTo=${returnTo}`} replace />;
  }
  if (!isStaff(me.data) || (adminOnly && !isAdmin(me.data))) {
    return <EmptyState title={t('admin.noAccess')} hint={t('admin.noAccessHint')} />;
  }
  return <>{children}</>;
}
