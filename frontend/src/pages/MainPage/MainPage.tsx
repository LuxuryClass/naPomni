// src/pages/MainPage/MainPage.tsx
import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ReminderFormModal } from '../../components/reminders/ReminderFormModal/ReminderFormModal';
import { ROUTES } from '../../routes';
import { Add, Calendar, Search } from '@skbkontur/react-icons';
import { Button, Input, Loader, Tabs, Toast } from '@skbkontur/react-ui';
import { CalendarPanel } from '../../components/calendar/CalendarPanel/CalendarPanel';
import { Sidebar } from '../../components/layout/Sidebar/Sidebar';
import { ReminderCard } from '../../components/reminders/ReminderCard/ReminderCard';
import { ReminderDetailsModal } from '../../components/reminders/ReminderDetailsModal/ReminderDetailsModal';
import { useReminders } from '../../hooks/useReminders';
import { CURRENT_USER, TEAMS } from '../../mocks';
import type { Reminder, ReminderDraft } from '../../types';
import { getGroup, type ReminderGroup } from '../../utils/date';
import s from './MainPage.module.css';

const GROUPS = [
  { key: 'today', title: 'Сегодня' },
  { key: 'week', title: 'Эта неделя' },
  { key: 'later', title: 'Далее' },
] as const;

const ARCHIVE_MONTH_FORMAT = new Intl.DateTimeFormat('ru-RU', { month: 'long' });

type ReminderView = 'active' | 'archive';

interface ToastState {
  id: number;
  text: string;
}

export function MainPage() {
  const { items, loading, error, reload, create, update, remove } = useReminders();
  const { teamId: activeTeamId } = useParams();
  const activeTeam = TEAMS.find(team => team.id === activeTeamId);
  const [query, setQuery] = useState('');
  const [view, setView] = useState<ReminderView>('active');
  const [form, setForm] = useState<{ initial: Reminder | null; editing: boolean } | null>(null);
  const [viewedId, setViewedId] = useState<string | null>(null);
  const [toast, setToast] = useState<ToastState | null>(null);
  const [today, setToday] = useState(() => new Date());

  useEffect(() => {
    const now = new Date();
    const tomorrow = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1);
    const timer = setTimeout(() => setToday(new Date()), Math.max(0, tomorrow.getTime() - now.getTime()));
    return () => clearTimeout(timer);
  }, [today]);

  // Наш заменитель Toast.push: показываем и сами прячем через 4 секунды
  const show = (text: string) => setToast({ id: Date.now(), text });

  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(null), 4000);
    return () => clearTimeout(timer);
  }, [toast]);

  const reminderCountsByTeam = useMemo(() => {
    const counts = new Map<string, number>();
    for (const reminder of items) {
      counts.set(reminder.teamId, (counts.get(reminder.teamId) ?? 0) + 1);
    }
    return counts;
  }, [items]);
  const viewedReminder = items.find(reminder => reminder.id === viewedId);
  const openDetails = (reminder: Reminder) => setViewedId(reminder.id);

  const visible = useMemo(() => {
    const q = query.trim().toLowerCase();
    return items.filter(r =>
      (!activeTeamId || r.teamId === activeTeamId) &&
      (!q || r.title.toLowerCase().includes(q) || r.description.toLowerCase().includes(q)),
    );
  }, [items, activeTeamId, query]);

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

  const openCreate = () => setForm({ initial: null, editing: false });
  const openEdit = (reminder: Reminder) => setForm({ initial: reminder, editing: true });

  const handleSubmit = async (draft: ReminderDraft, editing?: Reminder) => {
    try {
      if (editing) {
        await update(editing.id, draft);
        show('Напоминание обновлено');
      } else {
        await create(draft);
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

  if (activeTeamId && !activeTeam) {
    return <main className={s.content}><h1>Команда не найдена</h1><Link to={ROUTES.main}>Все напоминания</Link></main>;
  }

  const renderCards = (reminders: Reminder[]) =>
    reminders.map((reminder, index) => (
      <ReminderCard
        key={reminder.id}
        reminder={reminder}
        team={TEAMS.find(team => team.id === reminder.teamId)}
        index={index}
        onOpen={openDetails}
        onComplete={handleComplete}
      />
    ));

  return (
    <div className={s.app} data-modal-open={Boolean(viewedReminder || form)}>
      <Sidebar
        teams={TEAMS}
        reminderCountsByTeam={reminderCountsByTeam}
        user={CURRENT_USER}
        onProfile={() => show('Профиль появится в следующей итерации')}
      />

      <main className={s.content}>
        <header className={s.header}>
          <div className={s.headerTop}>
            <h1>{view === 'archive' ? 'Архив' : activeTeam?.name ?? 'Все напоминания'}</h1>
            <div className={s.spacer} />
            <Button className="kontur-accent" size="medium" use="accent" icon={<Add size={16} />} onClick={openCreate}><span className={s.createLabel}>Создать напоминание</span></Button>
          </div>
          <div className={s.search}>
            <Input
              size="medium"
              value={query}
              onValueChange={setQuery}
              placeholder="Найти напоминание"
              rightIcon={<Search size={20} disableCompensation />}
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
          <div className={s.columns}>
            <section className={s.list}>
              <Tabs<ReminderView> value={view} onValueChange={setView} indicatorClassName={s.viewIndicator}>
                <Tabs.Tab className={s.viewTab} id="active" style={{ paddingBlock: 0, marginRight: 20 }}>Активные</Tabs.Tab>
                <Tabs.Tab className={s.viewTab} id="archive" style={{ paddingBlock: 0, marginLeft: 0 }}>Архив</Tabs.Tab>
              </Tabs>
              {displayedReminders.length === 0 ? (
                <div className={s.state}>
                  <Calendar size={32} color="#9AA0A8" />
                  <p>{query.trim() || activeTeamId
                    ? 'Ничего не найдено. Измените запрос или фильтр.'
                    : view === 'archive' ? 'Архив пока пуст.' : 'Пока нет активных напоминаний.'}</p>
                </div>
              ) : view === 'archive' ? (
                archiveMonths.map(month => (
                  <section key={month.key}>
                    <h2 className={s.groupTitle}>{month.title}</h2>
                    <div className={s.groupItems}>{renderCards(month.reminders)}</div>
                  </section>
                ))
              ) : (
                GROUPS.map(({ key, title }) =>
                  grouped[key].length > 0 && (
                    <section className={key === 'today' ? s.todayGroup : undefined} key={key}>
                      <h2 className={s.groupTitle}>{title}</h2>
                      <div className={s.groupItems}>
                        {renderCards(grouped[key])}
                      </div>
                    </section>
                  ),
                )
              )}
            </section>

            <CalendarPanel
              reminders={visible}
              teams={TEAMS}
              onOpenReminder={openDetails}
              onCompleteReminder={handleComplete}
            />
          </div>
        )}
      </main>

      {viewedReminder && (
        <ReminderDetailsModal
          key={viewedReminder.id}
          reminder={viewedReminder}
          team={TEAMS.find(team => team.id === viewedReminder.teamId)}
          onClose={() => setViewedId(null)}
          onEdit={openEdit}
          onComplete={handleComplete}
          onDuplicate={source => setForm({ initial: source, editing: false })}
        />
      )}

      {form && (
        <ReminderFormModal
          teams={TEAMS}
          initial={form.initial}
          editing={form.editing}
          onDelete={async id => {
            await remove(id);
            show('Напоминание удалено');
          }}
          defaultTeamId={activeTeamId}
          onClose={() => setForm(null)}
          onSubmit={draft => handleSubmit(draft, form.editing ? form.initial ?? undefined : undefined)}
        />
      )}

      {toast && (
        <Toast key={toast.id} onClose={() => setToast(null)}>
          {toast.text}
        </Toast>
      )}
    </div>
  );
}
