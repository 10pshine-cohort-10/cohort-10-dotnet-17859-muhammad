import { useQuery } from '@tanstack/react-query'
import { ChevronLeft, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { PageHeader } from '../../components/PageHeader'
import { Alert } from '../../components/ui/Alert'
import { Button } from '../../components/ui/Button'
import { buttonStyles } from '../../components/ui/button-styles'
import { tasksApi } from '../../lib/api'
import { formatDate } from '../../lib/format'
import type { TaskInput, TaskStatus } from '../../lib/types'

const statusLabel: Record<TaskStatus, string> = {
  Todo: 'To do',
  InProgress: 'In progress',
  Done: 'Done',
}

export function TaskDetailPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [deleteArmed, setDeleteArmed] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)

  const task = useQuery({
    queryKey: ['task', id],
    queryFn: () => tasksApi.get(id!),
    enabled: Boolean(id),
  })

  if (!id) return null

  if (task.isPending) {
    return (
      <p className="border-b border-line py-10 text-sm text-muted" role="status">
        Loading task
      </p>
    )
  }

  if (task.isError) {
    return (
      <div className="max-w-[420px]">
        <Alert>The task could not be loaded. It may have been deleted.</Alert>
        <Link to="/tasks" className={buttonStyles('secondary', 'mt-6')}>
          Back to tasks
        </Link>
      </div>
    )
  }

  const current = task.data

  async function setStatus(next: TaskStatus) {
    if (!current) return
    setActionError(null)
    const input: TaskInput = {
      title: current.title,
      description: current.description,
      status: next,
      priority: current.priority,
      categoryId: current.categoryId,
      assigneeId: current.assigneeId,
      dueDateUtc: current.dueDateUtc,
      rowVersion: current.rowVersion,
    }
    try {
      await tasksApi.update(current.id, input)
      await task.refetch()
    } catch (error) {
      const status = (error as { status?: number }).status
      setActionError(
        status === 409
          ? 'This task changed elsewhere. Reload to get the latest version.'
          : 'The change could not be saved. Try again.',
      )
    }
  }

  async function handleDelete() {
    if (!current) return
    try {
      await tasksApi.delete(current.id)
      navigate('/tasks')
    } catch {
      setActionError('The task could not be deleted. Try again.')
      setDeleteArmed(false)
    }
  }

  return (
    <>
      <Link
        to="/tasks"
        className="inline-flex items-center gap-1.5 text-sm text-muted hover:text-ink"
      >
        <ChevronLeft aria-hidden="true" className="size-4" strokeWidth={1.8} />
        Back to tasks
      </Link>

      <div className="mt-4">
        <PageHeader title={current.title}>
          <div className="flex flex-wrap items-center gap-3">
            {current.status !== 'Done' ? (
              <Button onClick={() => setStatus('Done')}>Mark done</Button>
            ) : (
              <Button variant="secondary" onClick={() => setStatus('InProgress')}>
                Reopen
              </Button>
            )}
            <Link to={`/tasks/${current.id}/edit`} className={buttonStyles('secondary')}>
              Edit
            </Link>
            {deleteArmed ? (
              <Button variant="danger" onClick={handleDelete}>
                Confirm delete
              </Button>
            ) : (
              <Button variant="ghost" onClick={() => setDeleteArmed(true)}>
                <Trash2 aria-hidden="true" className="size-4" strokeWidth={1.8} />
                Delete
              </Button>
            )}
          </div>
        </PageHeader>
      </div>

      {actionError ? (
        <div className="mt-6">
          <Alert>{actionError}</Alert>
        </div>
      ) : null}

      <dl className="mt-8 divide-y divide-line border-y border-line">
        <div className="grid gap-1 py-4 sm:grid-cols-[160px_minmax(0,1fr)] sm:gap-6">
          <dt className="text-sm text-muted">Status</dt>
          <dd className="text-sm font-medium">{statusLabel[current.status]}</dd>
        </div>
        <div className="grid gap-1 py-4 sm:grid-cols-[160px_minmax(0,1fr)] sm:gap-6">
          <dt className="text-sm text-muted">Priority</dt>
          <dd className="text-sm font-medium">{current.priority}</dd>
        </div>
        <div className="grid gap-1 py-4 sm:grid-cols-[160px_minmax(0,1fr)] sm:gap-6">
          <dt className="text-sm text-muted">Category</dt>
          <dd className="text-sm">{current.categoryName ?? "-"}</dd>
        </div>
        <div className="grid gap-1 py-4 sm:grid-cols-[160px_minmax(0,1fr)] sm:gap-6">
          <dt className="text-sm text-muted">Assignee</dt>
          <dd className="text-sm">{current.assigneeName ?? current.assigneeEmail ?? "Unassigned"}</dd>
        </div>
        <div className="grid gap-1 py-4 sm:grid-cols-[160px_minmax(0,1fr)] sm:gap-6">
          <dt className="text-sm text-muted">Due date</dt>
          <dd className="text-sm tabular">{formatDate(current.dueDateUtc)}</dd>
        </div>
      </dl>

      {current.description ? (
        <section aria-labelledby="task-description" className="mt-8">
          <h2 id="task-description" className="text-base font-semibold">
            Description
          </h2>
          <p className="mt-2 max-w-[70ch] text-sm leading-relaxed whitespace-pre-wrap">
            {current.description}
          </p>
        </section>
      ) : (
        <p className="mt-8 text-sm text-muted">No description.</p>
      )}

      <p className="mt-10 border-t border-line pt-4 text-xs text-muted tabular">
        Created {formatDate(current.createdAtUtc)} · Updated {formatDate(current.updatedAtUtc)}
      </p>
    </>
  )
}
