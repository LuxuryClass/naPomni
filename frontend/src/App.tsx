import { AppLayout } from './components/layout/AppLayout';
import { TeamPage } from './pages/TeamPage/TeamPage';
import { SettingsPage } from './pages/SettingsPage/SettingsPage';
import { InvitePage } from './pages/TeamPage/Invite';
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router-dom';
import { MainPage } from './pages/MainPage/MainPage';
import { ProfilePage } from './pages/ProfilePage/ProfilePage';
import { ROUTES } from './routes';
import { RequireAuth } from './auth/RequireAuth';
import { loadSession } from './api/auth';

const router = createBrowserRouter([
  {
    loader: ({ request }) => loadSession(request.signal),
    hydrateFallbackElement: <main>Проверяем сессию…</main>,
    element: <RequireAuth />,
    errorElement: <main>Не удалось проверить сессию. <button onClick={() => window.location.reload()}>Повторить</button></main>,
    children: [
      { path: '/', element: <InvitePage /> },
      { path: ROUTES.login, element: <Navigate to={ROUTES.main} replace /> },
      {
        element: <AppLayout />,
        children: [
          { path: ROUTES.main, element: <MainPage /> },
          { path: ROUTES.teamReminders, element: <MainPage /> },
          { path: ROUTES.teamEditor, element: <TeamPage /> },
          { path: ROUTES.settings, element: <SettingsPage /> },
        ],
      },
      { path: ROUTES.profile, element: <ProfilePage /> },
    ],
  },
  { path: '*', element: <Navigate to={ROUTES.main} replace /> },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
