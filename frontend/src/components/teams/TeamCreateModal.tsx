import { teamInitials } from '../../utils/teamInitials';
import { useState } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import type { TeamDraft, TeamIconName } from '../../types';
import { TeamIcon } from './TeamIcon';
import s from './TeamCreateModal.module.css';

const colors = [
  ['blue', 'Синий'], ['purple', 'Фиолетовый'], ['green', 'Зелёный'],
  ['orange', 'Оранжевый'], ['teal', 'Бирюзовый'], ['pink', 'Красный'],
];
const choices: [TeamIconName | undefined, string][] = [
  [undefined, 'Инициалы'], ['rocket', 'Ракета'], ['code', 'Код'],
  ['star', 'Звезда'], ['briefcase', 'Портфель'], ['heart', 'Сердце'],
];

interface Props {
  onCreate: (draft: TeamDraft) => void;
  onClose: () => void;
}

export function TeamCreateModal({ onCreate, onClose }: Props) {
  const [name, setName] = useState('');
  const [color, setColor] = useState('blue');
  const [icon, setIcon] = useState<TeamIconName>();
  const [error, setError] = useState('');
  const [saveError, setSaveError] = useState('');
  const background = 'var(--team-' + color + ')';

  function submit() {
    if (!name.trim() || /\p{Cc}/u.test(name.trim())) {
      setError('Введите название команды без управляющих символов.');
      return;
    }
    try {
      onCreate({ name, color: background, icon });
    } catch {
      setSaveError('Не удалось сохранить команду. Проверьте доступ к хранилищу браузера.');
    }
  }

  return (
    <Modal onClose={onClose} width="min(500px, 96vw)">
      <Modal.Header>Создание команды</Modal.Header>
      <Modal.Body>
        <div className={s.body}>
          <div>
            <div className={s.label}>Название команды</div>
            <Input autoFocus aria-label="Название команды" placeholder="Например, Разработка"
              width="100%" size="medium" maxLength={100} value={name} error={Boolean(error)}
              onValueChange={value => { setName(value); setError(''); }}
              onKeyDown={event => { if (event.key === 'Enter') submit(); }} />
            {error && <div role="alert" className={s.error}>{error}</div>}
          </div>
          <div role="group" aria-label="Иконка команды">
            <div className={s.label}>Иконка команды</div>
            <div className={s.options}>
              {choices.map(([value, label]) => (
                <button key={label} type="button" className={s.icon} style={{ background }}
                  aria-label={label} title={label} aria-pressed={icon === value} onClick={() => setIcon(value)}>
                  <TeamIcon icon={value} short={teamInitials(name) || 'АБ'} />
                </button>
              ))}
            </div>
          </div>
          <div role="group" aria-label="Цвет иконки">
            <div className={s.label}>Цвет иконки</div>
            <div className={s.options}>
              {colors.map(([value, label]) => (
                <button key={value} type="button" className={s.color} style={{ background: 'var(--team-' + value + ')' }}
                  aria-label={label} title={label} aria-pressed={color === value} onClick={() => setColor(value)} />
              ))}
            </div>
          </div>
          <p>Вы станете администратором этой команды.</p>
          {saveError && <div role="alert" className={s.error}>{saveError}</div>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          <Button size="medium" use="accent" className="reminder-primary" onClick={submit}>Создать команду</Button>
          <Button size="medium" onClick={onClose}>Отменить</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
