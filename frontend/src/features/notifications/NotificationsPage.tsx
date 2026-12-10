import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bell, CheckCheck } from 'lucide-react'
import { Link } from 'react-router'
import { PageHeader } from '../../components/PageHeader'
import { Alert } from '../../components/ui/Alert'
import { Button } from '../../components/ui/Button'
import { notificationsApi } from '../../lib/api'
import { formatDateTime } from '../../lib/format'

export function NotificationsPage() {
  const queryClient = useQueryClient()

  const inbox = useQuery({
    queryKey: ['notifications', 'inbox'],
    queryFn: () => notificationsApi.list(),
  })

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['notifications'] })
  }

  const markRead = useMutation({
    mutationFn: notificationsApi.markRead,
    onSuccess: invalidate,
  })

  const markAllRead = useMutation({
    mutationFn: notificationsApi.markAllRead,
    onSuccess: invalidate,
  })

  const items = inbox.data?.items ?? []
  const unread = inbox.data?.unread ?? 0

  return (
    <>
      <PageHeader
        title="Notifications"
        description="Handoffs, assignments, and changes that involve you."
      >
        <Button
          variant="secondary"
          onClick={() => markAllRead.mutate()}
          disabled={unread === 0 || markAllRead.isPending}
        >
          <CheckCheck aria-hidden="true" className="size-4" strokeWidth={1.8} />
          {markAllRead.isPending ? 'Marking' : 'Mark all read'}
        </Button>
      </PageHeader>

      {markRead.isError || markAllRead.isError ? (
        <div className="mt-6">
          <Alert>That notification could not be updated. Try again.</Alert>
        </div>
      ) : null}

      {inbox.isLoading ? (
        <p role="status" className="border-b border-line py-12 text-sm text-muted">
          Loading notifications
        </p>
      ) : inbox.isError ? (
        <div className="mt-6">
          <Alert>
            The notifications could not load.{' '}
            <button type="button" onClick={() => inbox.refetch()} className="underline">
              Retry
            </button>
          </Alert>
        </div>
      ) : items.length === 0 ? (
        <div className="border-b border-line py-14">
          <Bell aria-hidden="true" className="size-7 text-line-strong" strokeWidth={1.5} />
          <p className="mt-4 text-lg font-medium">You are all caught up.</p>
          <p className="mt-2 max-w-[54ch] text-sm leading-relaxed text-muted">
            When someone assigns you a task or changes one you own, it shows up here.
          </p>
        </div>
      ) : (
        <ul className="mt-8 divide-y divide-line border-b border-line">
          {items.map((notification) => {
            const title = notification.taskId ? (
              <Link
                to={`/tasks/${notification.taskId}`}
                onClick={() => {
                  if (!notification.isRead) markRead.mutate(notification.id)
                }}
                className="font-medium text-ink underline-offset-4 hover:underline"
              >
                {notification.title}
              </Link>
            ) : (
              <span className="font-medium text-ink">{notification.title}</span>
            )

            return (
              <li key={notification.id} className="flex items-start gap-4 py-4">
                <span
                  aria-hidden="true"
                  className={
                    notification.isRead
                      ? 'mt-2 size-1.5 shrink-0 bg-transparent'
                      : 'mt-2 size-1.5 shrink-0 bg-accent'
                  }
                />
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
                    <p className="text-sm">
                      {title}
                      {!notification.isRead ? (
                        <span className="sr-only"> (unread)</span>
                      ) : null}
                    </p>
                    <time
                      dateTime={notification.createdAtUtc}
                      className="text-xs text-muted tabular"
                    >
                      {formatDateTime(notification.createdAtUtc)}
                    </time>
                  </div>
                  {notification.body ? (
                    <p className="mt-1 truncate text-sm text-muted">{notification.body}</p>
                  ) : null}
                </div>
                {!notification.isRead ? (
                  <button
                    type="button"
                    onClick={() => markRead.mutate(notification.id)}
                    className="shrink-0 text-xs font-medium text-accent underline-offset-4 hover:underline"
                  >
                    Mark read
                  </button>
                ) : null}
              </li>
            )
          })}
        </ul>
      )}
    </>
  )
}
