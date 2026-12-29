import { useState, type FormEvent } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import { IconEyeOpenRegular24 } from '@skbkontur/icons/IconEyeOpenRegular24';
import { IconEyeOffRegular24 } from '@skbkontur/icons/IconEyeOffRegular24';
import { changePassword, getPasswordError } from '../../../api/auth';
import { errorMessage } from '../../../api/client';
import { useAppLayout } from '../../../components/layout/AppLayout';
import shared from '../SettingsPage.module.css';
import s from './PasswordSection.module.css';

export function PasswordSection() {
  const [open, setOpen] = useState(false);

  return (
    <section className={shared.section} data-modal-open={open}>
      <h3>Безопасность</h3>
      <div className={shared.row}>
        <div>
          <strong>Пароль</strong>
          <p>Изменение пароля аккаунта</p>
        </div>
        <Button size="large" onClick={() => setOpen(true)}>Изменить</Button>
      </div>
      {open && <PasswordModal onClose={() => setOpen(false)} />}
    </section>
  );
}

const fields = [
  { id: 'current', label: 'Текущий пароль' },
  { id: 'next', label: 'Новый пароль' },
  { id: 'repeat', label: 'Повторите новый пароль' },
] as const;
const lengthHint = 'Новый пароль должен содержать от 8 до 100 символов';

function PasswordModal({ onClose }: { onClose: () => void }) {
  const { show } = useAppLayout();
  const [values, setValues] = useState({ current: '', next: '', repeat: '' });
  const [visible, setVisible] = useState({ current: false, next: false, repeat: false });
  const [validate, setValidate] = useState(false);
  const [wrongPassword, setWrongPassword] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const { current, next, repeat } = values;
  const errors = {
    current: !current.trim() ? 'Введите текущий пароль' : wrongPassword ? 'Неверный текущий пароль' : '',
    next: getPasswordError(next),
    repeat: !repeat ? 'Повторите новый пароль' : next !== repeat ? 'Пароли не совпадают' : '',
  };

  async function submit(event: FormEvent) {
    event.preventDefault();
    setValidate(true);
    if (saving || Object.values(errors).some(Boolean)) return;
    setSaving(true);
    setError('');
    try {
      if (!await changePassword(current, next)) {
        setWrongPassword(true);
        return;
      }
      onClose();
      show('Пароль изменен');
    } catch (reason) {
      setError(errorMessage(reason, 'Не удалось изменить пароль. Попробуйте ещё раз.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal width="min(744px, 96vw)" onClose={onClose} disableClose={saving} alignTop>
      <Modal.Header>Изменение пароля</Modal.Header>
      <Modal.Body>
        <form className={s.form} noValidate onSubmit={submit}>
          <p>Введите текущий пароль и придумайте новый</p>
          {fields.map(({ id, label }) => (
            <div key={id} className={s.field}>
              <label htmlFor={id}>{label}</label>
              <Input size="large" width="100%" id={id} type={visible[id] ? 'text' : 'password'}
                autoComplete={id === 'current' ? 'current-password' : 'new-password'}
                value={values[id]} maxLength={100} disabled={saving} required error={validate && !!errors[id]}
                onValueChange={value => {
                  if (id === 'current') setWrongPassword(false);
                  setValues({ ...values, [id]: value });
                }}
                rightIcon={() => (
                  <button type="button" className={shared.iconButton} disabled={saving}
                    aria-label={(visible[id] ? 'Скрыть' : 'Показать') + ' поле «' + label + '»'}
                    onClick={() => setVisible({ ...visible, [id]: !visible[id] })}>
                    {visible[id] ? <IconEyeOffRegular24 align="none" /> : <IconEyeOpenRegular24 align="none" />}
                  </button>
                )} />
              {validate && errors[id] && <span className={shared.error} role="alert">{errors[id]}</span>}
            </div>
          ))}
          {(!validate || !errors.next) && <p className={shared.hint}>{lengthHint}</p>}
          {error && <span role="alert" className={shared.error}>{error}</span>}
          <div className={s.actions}>
            <Button type="button" size="large" disabled={saving} onClick={onClose}>Отменить</Button>
            <Button type="submit" size="large" className="kontur-accent" use="accent" loading={saving}>Сохранить пароль</Button>
          </div>
        </form>
      </Modal.Body>
    </Modal>
  );
}
