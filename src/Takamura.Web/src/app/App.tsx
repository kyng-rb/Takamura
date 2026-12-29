import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider, type RouterHistory } from '@tanstack/react-router';
import { useMemo } from 'react';
import { ApiError } from '../api/client';
import { SignIn } from '../auth/SignIn';
import { useSession } from '../auth/session';
import { ThemeProvider } from '../theme/ThemeProvider';
import { buildRouter } from './router';

/** Only an unreachable or broken server is worth asking again. */
const retry = (failures: number, error: Error) => failures < 2 && error instanceof ApiError && (error.status === 0 || error.status >= 500);

/** Each session has its own cache, so nothing read by one person is ever shown to the next. */
function SignedIn({ history }: { history?: RouterHistory }) {
  const client = useMemo(() => new QueryClient({ defaultOptions: { queries: { retry, staleTime: 30_000 } } }), []);
  const router = useMemo(() => buildRouter(history), [history]);
  return (
    <QueryClientProvider client={client}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}

export function App({ history }: { history?: RouterHistory }) {
  const session = useSession();
  return (
    <ThemeProvider>
      <Notifications position="bottom-left" zIndex={400} />
      {session ? <SignedIn key={session} history={history} /> : <SignIn />}
    </ThemeProvider>
  );
}
