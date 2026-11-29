import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { Provider } from 'react-redux';
import { store } from './app/store';
import App from './App';
import './styles/index.scss';
import { migrateAllStorage } from './compat/migrateStorageKeys';

// FE-REN-001: carry pre-rename preferences over before anything reads them.
migrateAllStorage();

// The Redux Provider wraps the whole app so every feature reads from the single store.
createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Provider store={store}>
      <App />
    </Provider>
  </StrictMode>,
);
