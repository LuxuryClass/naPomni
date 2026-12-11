import { createBrowserRouter, Navigate, RouterProvider } from 'react-router-dom';
import { MainPage } from './pages/MainPage/MainPage';
import { ProfilePage } from './pages/ProfilePage/ProfilePage';
import { LoginPage } from './pages/LoginPage/LoginPage';
import { ROUTES } from './routes';

const router = createBrowserRouter([
  { path: ROUTES.login, element: <LoginPage /> },
  { path: ROUTES.main, element: <MainPage /> },
  { path: ROUTES.teamReminders, element: <MainPage /> },
  { path: ROUTES.teamEditor, element: <MainPage page="teamEditor" /> },
  { path: ROUTES.settings, element: <MainPage page="settings" /> },
  { path: ROUTES.profile, element: <ProfilePage /> },
  { path: '*', element: <Navigate to={ROUTES.login} replace /> },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
