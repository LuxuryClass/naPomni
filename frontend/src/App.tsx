import { Navigate, Route, Routes } from 'react-router-dom';
import { ReminderFormRoute } from './pages/ReminderFormRoute/ReminderFormRoute';
import { MainPage } from './pages/MainPage/MainPage';
import { ProfilePage } from './pages/ProfilePage/ProfilePage';
import { ROUTES } from './routes';

export default function App() {
  return (
    <Routes>
      <Route path={ROUTES.main} element={<MainPage />}>
        <Route path="new" element={<ReminderFormRoute />} />
      </Route>
      <Route path={ROUTES.teamReminders} element={<MainPage />}>
        <Route path="new" element={<ReminderFormRoute />} />
        <Route path=":id/edit" element={<ReminderFormRoute />} />
      </Route>
      <Route path={ROUTES.profile} element={<ProfilePage />} />
      <Route path="*" element={<Navigate to={ROUTES.main} replace />} />
    </Routes>
  );
}
