import { useEffect, useState } from 'react';
import { useBlocker } from 'react-router-dom';

export function useUnsavedChanges(dirty: boolean, onClose: () => void, saving = false) {
  const [confirmExit, setConfirmExit] = useState(false);
  const blocker = useBlocker(dirty);

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = true;
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  function requestClose() {
    if (saving) return;
    if (dirty) setConfirmExit(true);
    else onClose();
  }

  function stay() {
    setConfirmExit(false);
    if (blocker.state === 'blocked') blocker.reset();
  }

  function leave() {
    if (blocker.state === 'blocked') blocker.proceed();
    onClose();
  }

  return { confirmExit: confirmExit || blocker.state === 'blocked', requestClose, stay, leave };
}
