import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AdminLayout } from './components/AdminLayout'
import { RequireAuth } from './components/RequireAuth'
import { AccountPage } from './pages/admin/AccountPage'
import { MorePage } from './pages/admin/MorePage'
import { PictureMakerPage } from './pages/admin/PictureMakerPage'
import { PlanWeekPage } from './pages/admin/PlanWeekPage'
import { SkyPage } from './pages/admin/SkyPage'
import { SocialPage } from './pages/admin/SocialPage'
import { SocialPostPage } from './pages/admin/SocialPostPage'
import { StudioFactsPage } from './pages/admin/StudioFactsPage'
import { UsersPage } from './pages/admin/UsersPage'
import { LoginPage } from './pages/LoginPage'
import { SetPasswordPage } from './pages/SetPasswordPage'

export const router = createBrowserRouter([
  { path: '/', element: <Navigate to="/admin" replace /> },
  { path: '/login', element: <LoginPage /> },
  { path: '/set-password', element: <SetPasswordPage /> },
  {
    path: '/admin',
    element: (
      <RequireAuth>
        <AdminLayout />
      </RequireAuth>
    ),
    children: [
      { index: true, element: <Navigate to="/admin/social" replace /> },
      { path: 'more', element: <MorePage /> },
      { path: 'account', element: <AccountPage /> },
      { path: 'users', element: <RequireAuth permission="Users.Manage"><UsersPage /></RequireAuth> },
      { path: 'sky', element: <RequireAuth permission="AI.Use"><SkyPage /></RequireAuth> },
      { path: 'studio-facts', element: <RequireAuth permission="Studio.Edit"><StudioFactsPage /></RequireAuth> },
      { path: 'plan', element: <RequireAuth permission="AI.Use"><PlanWeekPage /></RequireAuth> },
      { path: 'social', element: <RequireAuth permission="AI.Use"><SocialPage /></RequireAuth> },
      { path: 'picture-maker', element: <RequireAuth permission="AI.Use"><PictureMakerPage /></RequireAuth> },
      { path: 'social/posts/:id', element: <RequireAuth permission="AI.Use"><SocialPostPage /></RequireAuth> },
    ],
  },
])
