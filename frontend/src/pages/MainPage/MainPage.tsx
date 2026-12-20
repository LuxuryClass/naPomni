// src/pages/MainPage/MainPage.tsx
import { useEffect, useMemo, useState } from 'react';
import { useAppLayout, type ReminderView } from '../../components/layout/AppLayout';
import { ReminderFormModal } from '../../components/reminders/ReminderFormModal/ReminderFormModal';
import { IconCalendarRegular32 } from '@skbkontur/icons/IconCalendarRegular32';
import { IconPlusRegular16 } from '@skbkontur/icons/IconPlusRegular16';
import { IconSearchLoupeRegular20 } from '@skbkontur/icons/IconSearchLoupeRegular20';
import { IconFoldersRegular64 } from "@skbkontur/icons/IconFoldersRegular64";
import { Button, Input, Loader, Tabs } from '@skbkontur/react-ui';
import { CalendarPanel } from '../../components/calendar/CalendarPanel/CalendarPanel';
import { ReminderCard } from '../../components/reminders/ReminderCard/ReminderCard';
import { ReminderDetailsModal } from '../../components/reminders/ReminderDetailsModal/ReminderDetailsModal';
import { useReminderAnimations } from '../../hooks/useReminderAnimations';
import type { Reminder, ReminderDraft } from '../../types';
import { getGroup, type ReminderGroup } from '../../utils/date';
import s from './MainPage.module.css';

const GROUPS = [
  { key: 'today', title: 'Сегодня' },
  { key: 'week', title: 'Эта неделя' },
  { key: 'later', title: 'Далее' },
] as const;

const ARCHIVE_MONTH_FORMAT = new Intl.DateTimeFormat('ru-RU', { month: 'long' });

export function MainPage() {
  const { teams, activeTeam, reminders, query, setQuery, view, setView, show } = useAppLayout();
  const { items, loading, error, reload, create, update, remove } = reminders;
  const activeTeamId = activeTeam?.id;
  const [form, setForm] = useState<{ initial: Reminder | null } | null>(null);
  const [viewedId, setViewedId] = useState<string | null>(null);
  const { columnsRef, animateSave, animateRemoval } = useReminderAnimations(Boolean(form));
  const [today, setToday] = useState(() => new Date());

  useEffect(() => {
    const now = new Date();
    const tomorrow = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1);
    const timer = setTimeout(() => setToday(new Date()), Math.max(0, tomorrow.getTime() - now.getTime()));
    return () => clearTimeout(timer);
  }, [today]);

  const viewedReminder = items.find(reminder => reminder.id === viewedId);
  const openDetails = (reminder: Reminder) => setViewedId(reminder.id);

  const visible = useMemo(() => {
    const q = query.trim().toLowerCase();
    const teamIds = new Set(teams.map(team => team.id));
    return items.filter(r => teamIds.has(r.teamId) &&
      (!activeTeamId || r.teamId === activeTeamId) &&
      (!q || r.title.toLowerCase().includes(q) || r.description.toLowerCase().includes(q)),
    );
  }, [items, activeTeamId, query, teams]);

  const grouped = useMemo(() => {
    const groups: Record<ReminderGroup, Reminder[]> = { today: [], week: [], later: [], archive: [] };
    const sorted = [...visible].sort((a, b) => Date.parse(a.date) - Date.parse(b.date));
    for (const reminder of sorted) {
      groups[getGroup(reminder, today)].push(reminder);
    }
    groups.archive.reverse();
    return groups;
  }, [visible, today]);
  const archiveMonths = useMemo(() => {
    const months = new Map<string, { key: string; title: string; reminders: Reminder[] }>();
    for (const reminder of grouped.archive) {
      const date = new Date(reminder.date);
      const year = date.getFullYear();
      const key = `${year}-${date.getMonth()}`;
      let month = months.get(key);
      if (!month) {
        const name = ARCHIVE_MONTH_FORMAT.format(date);
        month = {
          key,
          title: `${name.charAt(0).toUpperCase()}${name.slice(1)} ${year}`,
          reminders: [],
        };
        months.set(key, month);
      }
      month.reminders.push(reminder);
    }
    return [...months.values()];
  }, [grouped.archive]);
  const activeReminders = useMemo(() => GROUPS.flatMap(({ key }) => grouped[key]), [grouped]);
  const displayedReminders = view === 'archive' ? grouped.archive : activeReminders;

  const openCreate = () => setForm({ initial: null });
  const openEdit = (reminder: Reminder) => setForm({ initial: reminder });

  const handleSubmit = async (draft: ReminderDraft) => {
    const editing = form?.initial;
    try {
      if (editing) {
        await update(editing.id, draft);
        animateSave(editing.id, 'edit');
        show('Напоминание обновлено');
      } else {
        const created = await create(draft);
        animateSave(created.id, 'create');
        show('Напоминание добавлено');
      }
    } catch (e) {
      show('Не удалось сохранить напоминание');
      throw e;
    }
  };

  const handleComplete = async (id: string) => {
    const reminder = items.find(item => item.id === id);
    if (!reminder) return;
    try {
      await update(id, { completed: !reminder.completed });
    } catch {
      show('Не удалось изменить статус напоминания');
    }
  };

  const renderCards = (reminders: Reminder[]) =>
    reminders.map((reminder, index) => (
      <ReminderCard
        key={reminder.id}
        reminder={reminder}
        team={teams.find(team => team.id === reminder.teamId)}
        index={index}
        onOpen={openDetails}
        onComplete={handleComplete}
      />
    ));

  return (
    <>
      <header className={s.header} data-modal-open={Boolean(viewedReminder || form)}>
        <div className={s.headerTop}>
          <h1 title={activeTeam?.name}>{activeTeam?.name ?? 'Все напоминания'}</h1>
          <div className={s.spacer} />
          <Button className="kontur-accent" size="medium" use="accent" icon={<IconPlusRegular16 />} onClick={openCreate}><span className={s.createLabel}>Создать напоминание</span></Button>
        </div>
        <div className={s.search}>
          <Input
            size="medium"
            value={query}
            onValueChange={setQuery}
            placeholder="Найти напоминание"
            rightIcon={<IconSearchLoupeRegular20 align="none" />}
            width="100%"
          />
        </div>
      </header>

      {loading ? (
        <div className={s.state}>
          <Loader active caption="Загружаем напоминания"><div className={s.stateBox} /></Loader>
        </div>
      ) : error ? (
        <div className={s.state}>
          <p>{error}</p>
          <Button onClick={reload}>Повторить</Button>
        </div>
      ) : (
        <div ref={columnsRef} className={s.columns}>
          <section className={s.list}>
            <Tabs<ReminderView> value={view} onValueChange={setView} indicatorClassName={s.viewIndicator}>
              <Tabs.Tab className={s.viewTab} id="active" style={{ paddingBlock: 0, marginRight: 20 }}>Активные</Tabs.Tab>
              <Tabs.Tab className={s.viewTab} id="archive" style={{ paddingBlock: 0, marginLeft: 0 }}>Архив</Tabs.Tab>
            </Tabs>
            {view === 'archive' && !query.trim() && displayedReminders.length === 0 ? (
              <section className={s.emptyArchive}>
                <IconFoldersRegular64 aria-hidden="true" />
                <h2>Нет архивных напоминаний</h2>
                <p>{activeTeam ? 'Для этой команды пока что нет архивных напоминаний.' : 'Пока ни у одной команды нет архивных напоминаний.'}</p>
              </section>
            ) : displayedReminders.length === 0 ? (
              <div className={s.state}>
                <IconCalendarRegular32 color="#9AA0A8" align="none" />
                <p>{query.trim() || activeTeamId
                  ? 'Ничего не найдено. Измените запрос или фильтр.'
                  : 'Пока нет активных напоминаний.'}</p>
              </div>
            ) : view === 'archive' ? (
              archiveMonths.map(month => (
                <section data-reminder-group key={month.key}>
                  <h2 className={s.groupTitle}>{month.title}</h2>
                  <div className={s.groupItems}>{renderCards(month.reminders)}</div>
                </section>
              ))
            ) : (
              GROUPS.map(({ key, title }) =>
                grouped[key].length > 0 && (
                  <section data-reminder-group className={key === 'today' ? s.todayGroup : undefined} key={key}>
                    <h2
                      className={s.groupTitle}
                      style={key !== 'today' ? { margin: '0 0 20px 10px' } : undefined}
                    >
                      {title}
                    </h2>
                    <div
                      className={s.groupItems}
                      style={key !== 'today' ? { margin: '0 10px 0px 10px' } : undefined}
                    >
                      {renderCards(grouped[key])}
                    </div>
                  </section>
                ),
              )
            )}
          </section>

          <CalendarPanel
            reminders={visible}
            teams={teams}
            onOpenReminder={openDetails}
            onCompleteReminder={handleComplete}
          />
        </div>
      )}

      {viewedReminder && (
        <ReminderDetailsModal
          key={viewedReminder.id}
          reminder={viewedReminder}
          team={teams.find(team => team.id === viewedReminder.teamId)}
          onClose={() => setViewedId(null)}
          onEdit={openEdit}
          onComplete={handleComplete}
          onDelete={async id => {
            await remove(id, () => {
              setViewedId(null);
              return animateRemoval(id);
            });
            show('Напоминание удалено');
          }}
        />
      )}

      {form && (
        <ReminderFormModal
          teams={teams}
          initial={form.initial}
          defaultTeamId={activeTeamId}
          onClose={() => setForm(null)}
          onSubmit={handleSubmit}
        />
      )}
    </>
  );
}
