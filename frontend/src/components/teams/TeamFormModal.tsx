import { teamInitials } from '../../utils/teamInitials';
import { useBlocker } from 'react-router-dom';
import { useEffect, useState } from 'react';
import { Button, Input, Modal } from '@skbkontur/react-ui';
import type { Team, TeamDraft, TeamIconName } from '../../types';
import { TeamIcon } from './TeamIcon';
import s from './TeamFormModal.module.css';

const colors = [
  ['blue', 'Синий'], ['purple', 'Фиолетовый'], ['green', 'Зелёный'],
  ['orange', 'Оранжевый'], ['teal', 'Бирюзовый'], ['pink', 'Красный'],
];
const choices: [TeamIconName | undefined, string][] = [
  [undefined, 'Инициалы'], ['rocket', 'Ракета'], ['code', 'Код'],
  ['star', 'Звезда'], ['briefcase', 'Портфель'], ['heart', 'Сердце'],
];

interface Props {
  team?: Team;
  onSave: (draft: TeamDraft) => void;
  onClose: () => void;
}

export function TeamFormModal({ team, onSave, onClose }: Props) {
  const [name, setName] = useState(team?.name ?? '');
  const [color, setColor] = useState(team?.color ?? 'var(--team-blue)');
  const [icon, setIcon] = useState<TeamIconName | undefined>(team?.icon);
  const [error, setError] = useState('');
  const [saveError, setSaveError] = useState('');
  const dirty = Boolean(team && (name !== team.name || color !== team.color || icon !== team.icon));
  const [confirmExit, setConfirmExit] = useState(false);
  const blocker = useBlocker(dirty);
  const close = () => dirty ? setConfirmExit(true) : onClose();
  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => { event.preventDefault(); event.returnValue = true; };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  if (confirmExit || blocker.state === 'blocked') {
    const stay = () => {
      if (blocker.state === 'blocked') blocker.reset();
      setConfirmExit(false);
    };
    return (
      <Modal onClose={stay} width="min(480px, 96vw)">
        <Modal.Header>Закрыть редактор команды?</Modal.Header>
        <Modal.Body>Изменения не сохранятся.</Modal.Body>
        <Modal.Footer>
          <div className={s.actions}>
            <Button use="danger" onClick={() => {
              if (blocker.state === 'blocked') blocker.proceed();
              onClose();
            }}>Закрыть</Button>
            <Button onClick={stay}>Отмена</Button>
          </div>
        </Modal.Footer>
      </Modal>
    );
  }

  function submit() {
    if (!name.trim() || /\p{Cc}/u.test(name.trim())) {
      setError('Введите название команды без управляющих символов.');
      return;
    }
    try {
      onSave({ name, color, icon });
    } catch {
      setSaveError('Не удалось сохранить команду. Проверьте доступ к хранилищу браузера.');
    }
  }

  return (
    <Modal onClose={close} width="min(500px, 96vw)">
      <Modal.Header>{team ? 'Редактирование команды' : 'Создание команды'}</Modal.Header>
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
                <button key={label} type="button" className={s.icon} style={{ background: color }}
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
                  aria-label={label} title={label} aria-pressed={color === 'var(--team-' + value + ')'} onClick={() => setColor('var(--team-' + value + ')')} />
              ))}
            </div>
          </div>
          {!team && <p>Вы станете администратором этой команды.</p>}
          {saveError && <div role="alert" className={s.error}>{saveError}</div>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          <Button size="medium" use="accent" className="reminder-primary" onClick={submit}>{team ? 'Сохранить' : 'Создать команду'}</Button>
          <Button size="medium" onClick={close}>Отменить</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
