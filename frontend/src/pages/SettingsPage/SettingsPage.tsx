import { useState, type FormEvent } from 'react';
import { useRevalidator } from 'react-router-dom';
import { Button, Input } from '@skbkontur/react-ui';
import { IconPeople1Regular32 } from '@skbkontur/icons/IconPeople1Regular32';
import { IconSecurityShieldRegular32 } from '@skbkontur/icons/IconSecurityShieldRegular32';
import { IconToolPencilRegular32 } from '@skbkontur/icons/IconToolPencilRegular32';
import { IconInfoCircleRegular32 } from '@skbkontur/icons/IconInfoCircleRegular32';
import { IconQuestionCircleRegular32 } from '@skbkontur/icons/IconQuestionCircleRegular32';
import { logout, updateProfile } from '../../api/auth';
import { useAppLayout } from '../../components/layout/AppLayout';
import { UserAvatar } from '../../components/layout/UserAvatar';
import { ROUTES } from '../../routes';
import s from './SettingsPage.module.css';

const sections = [
  { title: 'Профиль', icon: IconPeople1Regular32 },
  { title: 'Безопасность', icon: IconSecurityShieldRegular32 },
  { title: 'Внешний вид', icon: IconToolPencilRegular32 },
  { title: 'О сервисе', icon: IconInfoCircleRegular32 },
  { title: 'Помощь', icon: IconQuestionCircleRegular32 },
];

export function SettingsPage() {
  const { show } = useAppLayout();
  const [section, setSection] = useState(sections[0]);

  function handleLogout() {
    try {
      logout();
      window.location.replace(ROUTES.login);
    } catch {
      show('Не удалось выйти. Попробуйте ещё раз.');
    }
  }

  return (
    <div className={s.settings}>
      <nav className={s.menu} aria-label="Настройки">
        <h1>Настройки</h1>
        {sections.map(item => (
          <button key={item.title} type="button" aria-current={section === item ? 'true' : undefined}
            onClick={() => setSection(item)}>
            <item.icon align="none" />
            {item.title}
          </button>
        ))}
      </nav>
      <section className={s.content}>
        <h2>{section.title}</h2>
        <ProfileForm hidden={section !== sections[0]} />
        {section === sections[1] && (
          <Button size="large" onClick={handleLogout}>Выйти из аккаунта</Button>
        )}
      </section>
    </div>
  );
}

function ProfileForm({ hidden }: { hidden: boolean }) {
  const { user, show } = useAppLayout();
  const { revalidate } = useRevalidator();
  const [name, setName] = useState(user.name);
  const [lastName, setLastName] = useState(user.lastName);

  function save(event: FormEvent) {
    event.preventDefault();
    try {
      updateProfile(name, lastName);
      setName(name.trim());
      setLastName(lastName.trim());
      void revalidate();
      show('Профиль сохранён');
    } catch {
      show('Не удалось сохранить профиль. Попробуйте ещё раз.');
    }
  }

  return (
    <form hidden={hidden} className={s.form} onSubmit={save} onReset={() => {
      setName(user.name);
      setLastName(user.lastName);
    }}>
      <UserAvatar large name={name} lastName={lastName} />
      <div className={s.field}>
        <label htmlFor="lastName">Фамилия</label>
        <Input id="lastName" autoComplete="family-name" size="large" width="100%"
          value={lastName} onValueChange={setLastName} placeholder="Фамилия" />
      </div>
      <div className={s.field}>
        <label htmlFor="firstName">Имя</label>
        <Input id="firstName" autoComplete="given-name" size="large" width="100%"
          value={name} onValueChange={setName} placeholder="Имя" required />
      </div>
      <div className={s.field}>
        <label htmlFor="email">Электронная почта</label>
        <Input id="email" type="email" size="large" width="100%" value={user.email} readOnly />
      </div>
      <div className={s.actions}>
        <Button type="reset" size="large" width="100%">Отменить</Button>
        <Button className="kontur-accent" type="submit" size="large" width="100%"
          use="accent" disabled={!name.trim()}>Сохранить</Button>
      </div>
    </form>
  );
}
