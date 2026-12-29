import { teamInitials } from '../../utils/teamInitials';
import { errorMessage } from '../../api/client';
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges';
import { ConfirmModal } from '../ConfirmModal';
import { useState } from 'react';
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
  onSave: (draft: TeamDraft) => Promise<void>;
  onClose: () => void;
}

export function TeamFormModal({ team, onSave, onClose }: Props) {
  const [name, setName] = useState(team?.name ?? '');
  const [palette] = useState(() => {
    const styles = getComputedStyle(document.documentElement);
    return colors.map(([key, label]) => [styles.getPropertyValue('--team-' + key).trim().toUpperCase(), label]);
  });
  const initialColor = team?.color.startsWith('#') ? team.color.toUpperCase() :
    palette[colors.findIndex(([key]) => team?.color === `var(--team-${key})`)]?.[0] ?? palette[0][0];
  const [color, setColor] = useState(initialColor);
  const [icon, setIcon] = useState<TeamIconName | undefined>(team?.icon);
  const [error, setError] = useState('');
  const [saveError, setSaveError] = useState('');
  const [saving, setSaving] = useState(false);
  const dirty = Boolean(team && (name !== team.name || color !== initialColor || icon !== team.icon));
  const { confirmExit, requestClose, stay, leave } = useUnsavedChanges(dirty, onClose, saving);

  if (confirmExit) {
    return (
      <ConfirmModal title="Закрыть редактор команды?" width={480} actionsClassName={s.actions}
        confirmText="Закрыть" cancelText="Отмена" onConfirm={leave} onCancel={stay}>
        Изменения не сохранятся.
      </ConfirmModal>
    );
  }

  async function submit() {
    if (saving) return;
    if (!name.trim() || /\p{Cc}/u.test(name.trim())) {
      setError('Введите название команды без управляющих символов.');
      return;
    }
    setSaving(true);
    setSaveError('');
    try {
      await onSave({ name, color, icon });
    } catch (reason) {
      setSaveError(errorMessage(reason, 'Не удалось сохранить команду. Попробуйте ещё раз.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal onClose={requestClose} disableClose={saving} width="min(500px, 96vw)">
      <Modal.Header>{team ? 'Редактирование команды' : 'Создание команды'}</Modal.Header>
      <Modal.Body>
        <div className={s.body}>
          <div>
            <div className={s.label}>Название команды</div>
            <Input autoFocus disabled={saving} aria-label="Название команды" placeholder="Например, Разработка"
              width="100%" size="medium" maxLength={100} value={name} error={Boolean(error)}
              onValueChange={value => { setName(value); setError(''); }}
              onKeyDown={event => { if (event.key === 'Enter') submit(); }} />
            {error && <div role="alert" className={s.error}>{error}</div>}
          </div>
          <div role="group" aria-label="Иконка команды">
            <div className={s.label}>Иконка команды</div>
            <div className={s.options}>
              {choices.map(([value, label]) => (
                <button key={label} disabled={saving} type="button" className={s.icon} style={{ background: color }}
                  aria-label={label} title={label} aria-pressed={icon === value} onClick={() => setIcon(value)}>
                  <TeamIcon icon={value} short={teamInitials(name) || 'АБ'} />
                </button>
              ))}
            </div>
          </div>
          <div role="group" aria-label="Цвет иконки">
            <div className={s.label}>Цвет иконки</div>
            <div className={s.options}>
              {palette.map(([value, label]) => (
                <button key={value} disabled={saving} type="button" className={s.color} style={{ background: value }}
                  aria-label={label} title={label} aria-pressed={color === value} onClick={() => setColor(value)} />
              ))}
            </div>
          </div>
          {!team && <p>Вы станете администратором этой команды.</p>}
          {saveError && <div role="alert" className={s.error}>{saveError}</div>}
        </div>
      </Modal.Body>
      <Modal.Footer>
        <div className={s.actions}>
          <Button size="medium" use="accent" loading={saving} className="reminder-primary" onClick={submit}>{team ? 'Сохранить' : 'Создать команду'}</Button>
          <Button size="medium" disabled={saving} onClick={requestClose}>Отменить</Button>
        </div>
      </Modal.Footer>
    </Modal>
  );
}
