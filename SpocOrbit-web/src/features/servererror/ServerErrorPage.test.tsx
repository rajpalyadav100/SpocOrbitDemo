import { describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { ServerErrorPage } from './ServerErrorPage';

function renderAt(entry: string, element = <ServerErrorPage variant="public" />) {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[entry]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/server-error" element={element} />
            <Route path="/pricing" element={<p>Pricing stub</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const page = () => within(document.querySelector('.so-500') as HTMLElement);

// FE-500-001
describe('ServerErrorPage', () => {
  it('renders the approved copy, cards in order and their existing destinations', () => {
    renderAt('/server-error');

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Server Error');
    expect(screen.getByText('Oops! Something went wrong on our end.')).toBeInTheDocument();
    expect(page().getAllByRole('heading', { level: 2 }).map((h) => h.textContent)).toEqual([
      'Go to Home',
      'Try Again',
      'Help Center',
      'Contact Support',
      'Keep Growing with SpocOrbit',
    ]);
    expect(page().getByRole('link', { name: 'Go to Home' })).toHaveAttribute('href', '/');
    expect(page().getByRole('link', { name: 'Help Center' })).toHaveAttribute('href', '/help');
    page().getAllByRole('link', { name: 'Contact Support' }).forEach((a) => expect(a).toHaveAttribute('href', '/contact'));
    expect(page().getByRole('link', { name: /Start Free Trial/ })).toHaveAttribute('href', '/register');
    expect(page().getAllByRole('button', { name: 'Try Again' })).toHaveLength(2);
    // Shared header and footer come from the layout, not the page.
    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
  });

  it('runs one retry for repeated clicks, shows the busy state, then re-enables', async () => {
    let finish: () => void = () => {};
    const onRetry = vi.fn(
      () =>
        new Promise<void>((resolve) => {
          finish = () => resolve();
        }),
    );
    renderAt('/server-error', <ServerErrorPage variant="public" onRetry={onRetry} />);

    const [card, primary] = screen.getAllByRole('button', { name: /Try Again/ });
    fireEvent.click(primary);
    fireEvent.click(primary);
    fireEvent.click(card);

    expect(onRetry).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('button', { name: /Retrying…/ })).toBeDisabled();
    expect(card).toBeDisabled();
    expect(card).toHaveAttribute('aria-busy', 'true');

    await act(async () => finish());
    expect(primary).toBeEnabled();
    expect(primary).toHaveTextContent('Try Again');
    expect(card).toBeEnabled();
  });

  it('shows the generic message after a failed retry', () => {
    renderAt('/server-error', <ServerErrorPage variant="public" onRetry={vi.fn()} failedRetries={1} />);
    expect(screen.getByRole('status')).toHaveTextContent('We’re still having trouble. Please try again in a few minutes.');
  });

  it('on the /server-error route, Try Again returns to a safe ?from= path', () => {
    renderAt('/server-error?from=/pricing');
    fireEvent.click(screen.getAllByRole('button', { name: 'Try Again' })[1]);
    expect(screen.getByText('Pricing stub')).toBeInTheDocument();
  });
});
