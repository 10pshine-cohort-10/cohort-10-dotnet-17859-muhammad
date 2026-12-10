import { useQuery, useMutation, useQueryClient, keepPreviousData } from '@tanstack/react-query'
import { Link } from 'react-router'
import { PageHeader } from '../../components/PageHeader'
import { tasksApi } from '../../lib/api'
import { formatDate } from '../../lib/format'
import type { Task, TaskListQuery, TaskStatus } from '../../lib/types'
import { useAuth } from '../auth/useAuth'

const columns: Array<{ status: TaskStatus; label: string; tone: string }> = [
  { status: 'Todo', label: 'To do', tone: 'text-ink' },
  { status: 'InProgress', label: 'In progress', tone: 'text-accent' },
  { status: 'Done', label: 'Done', tone: 'text-success' },
]

export function KanbanPage() {
  const { user } = useAuth()
  const isAdmin = user?.roles.includes('Admin') ?? false
  const queryClient = useQueryClient()

  const filters: TaskListQuery = { page: 1, pageSize: 100, sortBy: 'dueDate', sortDir: 'asc' }
  const tasks = useQuery({
    queryKey: ['tasks', 'board'],
    queryFn: () => tasksApi.list(filters),
    placeholderData: keepPreviousData,
  })

  const moveMutation = useMutation({
    mutationFn: async ({ task, status }: { task: Task; status: TaskStatus }) =>
      tasksApi.update(task.id, {
        title: task.title,
        description: task.description,
        status,
        priority: task.priority,
        categoryId: task.categoryId,
        assigneeId: task.assigneeId,
        dueDateUtc: task.dueDateUtc,
        rowVersion: task.rowVersion,
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tasks'] }),
    onError: () => tasks.refetch(),
  })

  const items = tasks.data?.items ?? []

  return (
    <>
      <Link to="/tasks" className="inline-flex items-center gap-1.5 text-sm text-muted hover:text-ink">
        Back to tasks
      </Link>

      <div className="mt-4">
        <PageHeader title="Board" description="Drag tasks between columns to change their status." />
      </div>

      {tasks.isLoading ? (
        <p className="border-b border-line py-10 text-sm text-muted" role="status">
          Loading board
        </p>
      ) : tasks.isError ? (
        <div className="mt-6 border border-urgent/25 bg-urgent-soft px-3 py-2.5 text-sm text-urgent">
          The board could not load.{' '}
          <button type="button" onClick={() => tasks.refetch()} className="underline">
            Retry
          </button>
        </div>
      ) : (
        <div className="mt-8 grid gap-4 lg:grid-cols-3">
          {columns.map((column) => {
            const columnTasks = items.filter((task) => task.status === column.status)
            return (
              <section
                key={column.status}
                aria-label={column.label}
                className="border border-line bg-canvas"
                onDragOver={(event) => event.preventDefault()}
                onDrop={(event) => {
                  event.preventDefault()
                  const id = event.dataTransfer.getData('text/task-id')
                  const task = items.find((item) => item.id === id)
                  if (task && task.status !== column.status) {
                    moveMutation.mutate({ task, status: column.status })
                  }
                }}
              >
                <div className="flex items-center justify-between border-b border-line px-4 py-2.5">
                  <h2 className={`text-sm font-semibold ${column.tone}`}>{column.label}</h2>
                  <span className="text-xs text-muted tabular">{columnTasks.length}</span>
                </div>
                <ul className="min-h-[10rem] divide-y divide-line">
                  {columnTasks.length === 0 ? (
                    <li className="px-4 py-6 text-sm text-muted">Nothing here.</li>
                  ) : (
                    columnTasks.map((task) => (
                      <li
                        key={task.id}
                        draggable
                        onDragStart={(event) =>
                          event.dataTransfer.setData('text/task-id', task.id)
                        }
                        className="cursor-grab bg-surface px-4 py-3 transition-colors hover:bg-accent-soft/50 active:cursor-grabbing"
                      >
                        <Link
                          to={`/tasks/${task.id}`}
                          className="block text-sm font-medium text-ink underline-offset-4 hover:underline"
                        >
                          {task.title}
                        </Link>
                        <p className="mt-1 text-xs text-muted">
                          {task.priority}
                          {task.categoryName ? ` · ${task.categoryName}` : ''}
                          {task.dueDateUtc ? ` · due ${formatDate(task.dueDateUtc)}` : ''}
                        </p>
                        {isAdmin && task.assigneeName ? (
                          <p className="mt-0.5 text-xs text-muted">{task.assigneeName}</p>
                        ) : null}
                      </li>
                    ))
                  )}
                </ul>
              </section>
            )
          })}
        </div>
      )}

      {tasks.data && tasks.data.totalCount > items.length ? (
        <p className="mt-4 text-sm text-muted">
          Showing the first {items.length} of {tasks.data.totalCount} tasks.{' '}
          <Link to="/tasks" className="text-accent underline underline-offset-4">
            Use the list
          </Link>{' '}
          for the rest.
        </p>
      ) : null}
    </>
  )
}
