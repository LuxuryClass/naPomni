import { useState, type FormEvent } from 'react';
import { useRevalidator } from 'react-router-dom';
import { Button, Input } from '@skbkontur/react-ui';
import { IconCopyRegular24 } from '@skbkontur/icons/IconCopyRegular24';
import { updateProfile } from '../../../api/auth';
import { errorMessage } from '../../../api/client';
import { useAppLayout } from '../../../components/layout/AppLayout';
import { UserAvatar } from '../../../components/layout/UserAvatar';
import type { UserProfile } from '../../../types';
import shared from '../SettingsPage.module.css';
import s from './ProfileForm.module.css';

type Draft = Pick<UserProfile, 'name' | 'lastName'>;

function fieldError(field: keyof Draft, value: string) {
  if (field === 'name' && !value.trim()) return 'Введите имя';
  if (/\p{Cc}/u.test(value)) return 'Удалите управляющие символы';
  return '';
}

interface Props {
  draft: Draft;
  onChange: (draft: Draft) => void;
  dirty: boolean;
  onReset: () => void;
}

export function ProfileForm({ draft, onChange, dirty, onReset }: Props) {
  const { user, show } = useAppLayout();
  const { revalidate } = useRevalidator();
  const [saving, setSaving] = useState(false);
  const [validate, setValidate] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!dirty || saving) return;
    setValidate(true);
    const name = draft.name.trim();
    const lastName = draft.lastName.trim();
    if (fieldError('name', draft.name) || fieldError('lastName', draft.lastName)) return;

    setSaving(true);
    try {
      await updateProfile(name, lastName);
      await revalidate();
      onReset();
      setValidate(false);
      show('Профиль сохранён');
    } catch (reason) {
      show(errorMessage(reason, 'Не удалось сохранить изменения. Попробуйте ещё раз.'));
    } finally {
      setSaving(false);
    }
  }

  async function copyEmail() {
    try {
      await navigator.clipboard.writeText(user.email);
      show('Адрес скопирован');
    } catch {
      show('Скопируйте адрес вручную из поля электронной почты.');
    }
  }

  return (
    <form onSubmit={save} noValidate>
      <div className={s.summary}>
        <UserAvatar large name={user.name} lastName={user.lastName} />
        <div>
          <strong>{user.lastName} {user.name}</strong>
          <p>{user.email}</p>
        </div>
      </div>
      <div className={s.names}>
        {(['lastName', 'name'] as const).map(field => {
          const label = field === 'name' ? 'Имя' : 'Фамилия';
          const error = validate && fieldError(field, draft[field]);
          return (
            <div key={field} className={s.field}>
              <label htmlFor={field}>{label}</label>
              <Input id={field} autoComplete={field === 'name' ? 'given-name' : 'family-name'}
                size="large" width="100%" value={draft[field]} required={field === 'name'} maxLength={100}
                disabled={saving} error={!!error}
                onValueChange={value => onChange({ ...draft, [field]: value })} placeholder={label} />
              {error && <span className={shared.error} role="alert">{error}</span>}
            </div>
          );
        })}
      </div>
      <div className={s.field}>
        <label htmlFor="email">Электронная почта</label>
        <div className={s.email}>
          <input id="email" type="email" value={user.email} readOnly />
          <button type="button" onClick={copyEmail} className={shared.iconButton} aria-label="Скопировать адрес" title="Скопировать адрес">
            <IconCopyRegular24 align="none" />
          </button>
        </div>
      </div>
      {dirty && (
        <div className={s.actions}>
          <Button size="large" type="button" disabled={saving} onClick={() => {
            setValidate(false);
            onReset();
          }}>Отменить</Button>
          <Button size="large" type="submit" className="kontur-accent" use="accent" loading={saving}>Сохранить</Button>
        </div>
      )}
    </form>
  );
}
