import { QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, type createBrowserRouter } from 'react-router'
import { Toaster } from '@/components/ui/Toaster'
import { useLanguage } from '@/lib/i18n'
import { queryClient } from '@/lib/queryClient'

export function App({ router }: { router: ReturnType<typeof createBrowserRouter> }) {
  // The key renders everything anew in the other language, so components can simply call t().
  const language = useLanguage()
  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider key={language} router={router} />
      <Toaster />
    </QueryClientProvider>
  )
}
