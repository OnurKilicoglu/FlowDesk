import { Navigate, type RouteObject } from 'react-router'
import { AppShell } from '@/components/layout/AppShell'
import { AuthLayout } from '@/components/layout/AuthLayout'
import { RequireAnonymous, RequireAuth, SessionBoundary } from '@/features/auth/AuthGate'
import { LoginPage } from '@/features/auth/LoginPage'
import { RegisterPage } from '@/features/auth/RegisterPage'
import { AcceptInvitationPage } from '@/features/invitations/AcceptInvitationPage'
import { CustomerPage } from '@/features/customers/CustomerPage'
import { CustomersPage } from '@/features/customers/CustomersPage'
import { ActivityPage } from '@/features/activity/ActivityPage'
import { MembersPage } from '@/features/members/MembersPage'
import { AccountPage } from '@/features/profile/AccountPage'
import { ProjectsPage } from '@/features/projects/ProjectsPage'
import { MyTasksPage } from '@/features/tasks/MyTasksPage'
import { CreateWorkspacePage, OnboardingPage } from '@/features/workspaces/CreateWorkspacePage'
import { SettingsPage } from '@/features/workspaces/SettingsPage'
import { AccessDenied, HomeRedirect, RequireRole, WorkspaceBoundary } from '@/features/workspaces/WorkspaceRoutes'

export const routes: RouteObject[] = [
  {
    element: <SessionBoundary />,
    children: [
      {
        element: <AuthLayout />,
        children: [
          {
            element: <RequireAnonymous />,
            children: [
              { path: '/login', element: <LoginPage /> },
              { path: '/register', element: <RegisterPage /> },
            ],
          },
          { path: '/invite', element: <AcceptInvitationPage /> },
        ],
      },
      {
        element: <RequireAuth />,
        children: [
          {
            element: <AppShell />,
            children: [
              { path: '/', element: <HomeRedirect /> },
              { path: '/onboarding', element: <OnboardingPage /> },
              { path: '/workspaces/new', element: <CreateWorkspacePage /> },
              { path: '/account', element: <AccountPage /> },
              {
                path: '/w/:slug',
                element: <WorkspaceBoundary />,
                children: [
                  { index: true, element: <Navigate to="dashboard" replace /> },
                  {
                    path: 'dashboard',
                    lazy: async () => ({ Component: (await import('@/features/dashboard/DashboardPage')).DashboardPage }),
                  },
                  { path: 'activity', element: <ActivityPage /> },
                  { path: 'customers', element: <CustomersPage /> },
                  { path: 'customers/:customerId', element: <CustomerPage /> },
                  { path: 'projects', element: <ProjectsPage /> },
                  {
                    path: 'projects/:projectId',
                    // Loaded on demand, because only this page needs the drag and drop library.
                    lazy: async () => ({ Component: (await import('@/features/projects/ProjectPage')).ProjectPage }),
                  },
                  { path: 'my-tasks', element: <MyTasksPage /> },
                  { path: 'members', element: <MembersPage /> },
                  { element: <RequireRole role="Owner" />, children: [{ path: 'settings', element: <SettingsPage /> }] },
                ],
              },
              { path: '*', element: <AccessDenied /> },
            ],
          },
        ],
      },
    ],
  },
]
