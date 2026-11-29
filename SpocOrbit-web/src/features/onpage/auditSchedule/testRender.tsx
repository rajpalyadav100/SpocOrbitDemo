import type { ReactElement } from 'react';
import { render } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../../websites/websitesSlice';

/** Test helper for the DG-ON-013 Flow 2 pages: websites slice + a fixed signed-in user, page rendered at `url` for route `path`. */
export function renderAt(element: ReactElement, path: string, url: string, roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: () => ({ user: { roles }, status: 'authenticated' as const, error: null }) },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path={path} element={element} />
          <Route path="*" element={<div>navigated</div>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}
