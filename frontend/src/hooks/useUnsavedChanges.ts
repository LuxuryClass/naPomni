import { useCallback, useEffect, useState } from 'react';
import { useBlocker } from 'react-router-dom';

export function useUnsavedChanges(dirty: boolean, onClose: () => void, saving = false) {
  const [pending, setPending] = useState<(() => void) | null>(null);
  const blocker = useBlocker(dirty);
  const warn = useCallback((event: BeforeUnloadEvent) => {
    event.preventDefault();
    event.returnValue = true;
  }, []);

  useEffect(() => {
    if (!dirty) return;
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty, warn]);

  function requestAction(action: () => void) {
    if (saving) return;
    if (dirty) setPending(() => action);
    else action();
  }

  function stay() {
    setPending(null);
    if (blocker.state === 'blocked') blocker.reset();
  }

  function leave() {
    window.removeEventListener('beforeunload', warn);
    setPending(null);
    if (blocker.state === 'blocked') {
      blocker.proceed();
      onClose();
    } else {
      pending?.();
    }
  }

  const requestClose = () => requestAction(onClose);
  return { confirmExit: pending !== null || blocker.state === 'blocked', requestAction, requestClose, stay, leave };
}
