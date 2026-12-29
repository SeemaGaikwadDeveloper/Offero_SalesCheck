import type { RouteObject } from 'react-router';
import { AdminDashboard } from '../features/admin/AdminDashboard';
import { AdminLayout } from '../features/admin/AdminLayout';
import { AdminSalesPage } from '../features/admin/AdminSalesPage';
import { AuditLogPage } from '../features/admin/AuditLogPage';
import { BrandsAdminPage } from '../features/admin/BrandsAdminPage';
import { DataSourceEditorPage } from '../features/admin/DataSourceEditorPage';
import { DataSourcesPage } from '../features/admin/DataSourcesPage';
import { DuplicatesPage } from '../features/admin/DuplicatesPage';
import { ImportRunPage } from '../features/admin/ImportRunPage';
import { RequireStaff } from '../features/admin/RequireStaff';
import { RetailersAdminPage } from '../features/admin/RetailersAdminPage';
import { SaleEditorPage } from '../features/admin/SaleEditorPage';
import { StoresAdminPage } from '../features/admin/StoresAdminPage';
import { AccountPage } from '../features/account/AccountPage';
import { RegisterPage } from '../features/account/RegisterPage';
import {
  ConfirmEmailPage, ForgotPasswordPage, OptInConfirmPage, ResetPasswordPage, UnsubscribePage,
} from '../features/account/TokenPages';
import { LoginPage } from '../features/auth/LoginPage';
import { HomePage } from '../features/home/HomePage';
import { ImprintPage, PrivacyPage } from '../features/placeholder/LegalPages';
import { NotFoundPage } from '../features/placeholder/NotFoundPage';
import { RetailerPage } from '../features/retailers/RetailerPage';
import { SaleDetailPage } from '../features/sales/SaleDetailPage';
import { SalesPage } from '../features/sales/SalesPage';
import { StorePage } from '../features/stores/StorePage';
import { StoresPage } from '../features/stores/StoresPage';
import { Layout } from './Layout';

export const routes: RouteObject[] = [
  {
    element: <Layout />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'sales', element: <SalesPage /> },
      { path: 'sales/:id', element: <SaleDetailPage /> },
      { path: 'stores', element: <StoresPage /> },
      { path: 'stores/:id', element: <StorePage /> },
      { path: 'retailers/:slug', element: <RetailerPage /> },
      { path: 'login', element: <LoginPage /> },
      { path: 'register', element: <RegisterPage /> },
      { path: 'forgot-password', element: <ForgotPasswordPage /> },
      { path: 'reset-password', element: <ResetPasswordPage /> },
      { path: 'account', element: <AccountPage /> },
      { path: 'account/confirm', element: <ConfirmEmailPage /> },
      { path: 'alerts/confirm', element: <OptInConfirmPage /> },
      { path: 'unsubscribe', element: <UnsubscribePage /> },
      {
        path: 'admin',
        element: <AdminLayout />,
        children: [
          { index: true, element: <AdminDashboard /> },
          { path: 'sales', element: <AdminSalesPage /> },
          { path: 'sales/new', element: <SaleEditorPage /> },
          { path: 'sales/:id', element: <SaleEditorPage /> },
          { path: 'retailers', element: <RetailersAdminPage /> },
          { path: 'stores', element: <StoresAdminPage /> },
          { path: 'brands', element: <BrandsAdminPage /> },
          { path: 'data-sources', element: <DataSourcesPage /> },
          { path: 'data-sources/new', element: <RequireStaff adminOnly><DataSourceEditorPage /></RequireStaff> },
          { path: 'data-sources/:id', element: <DataSourceEditorPage /> },
          { path: 'import-runs/:id', element: <ImportRunPage /> },
          { path: 'duplicates', element: <DuplicatesPage /> },
          { path: 'audit', element: <RequireStaff adminOnly><AuditLogPage /></RequireStaff> },
        ],
      },
      { path: 'privacy', element: <PrivacyPage /> },
      { path: 'imprint', element: <ImprintPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];
