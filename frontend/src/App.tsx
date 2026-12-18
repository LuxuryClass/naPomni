import { InvitePage } from './pages/TeamPage/Invite';
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router-dom';
import { MainPage } from './pages/MainPage/MainPage';
import { ProfilePage } from './pages/ProfilePage/ProfilePage';
import { ROUTES } from './routes';
import { RequireAuth } from './auth/RequireAuth';
import { currentUser } from './api/auth';

const router = createBrowserRouter([
  {
    loader: () => currentUser(),
    element: <RequireAuth />,
    errorElement: <main>Не удалось проверить сессию. <button onClick={() => window.location.reload()}>Повторить</button></main>,
    children: [
      { path: '/', element: <InvitePage /> },
      { path: ROUTES.login, element: <Navigate to={ROUTES.main} replace /> },
      { path: ROUTES.main, element: <MainPage /> },
      { path: ROUTES.teamReminders, element: <MainPage /> },
      { path: ROUTES.teamEditor, element: <MainPage page="teamEditor" /> },
      { path: ROUTES.settings, element: <MainPage page="settings" /> },
      { path: ROUTES.profile, element: <ProfilePage /> },
    ],
  },
  { path: '*', element: <Navigate to={ROUTES.main} replace /> },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
