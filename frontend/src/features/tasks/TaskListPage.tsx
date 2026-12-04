import { useQuery, keepPreviousData } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { PageHeader } from '../../components/PageHeader'
import { buttonStyles } from '../../components/ui/button-styles'
import { Select } from '../../components/ui/Select'
import { categoriesApi, tasksApi } from '../../lib/api'
import { formatDate } from '../../lib/format'
import type { TaskListQuery, TaskPriority, TaskStatus } from '../../lib/types'
import { useAuth } from '../auth/useAuth'

const statusOptions: Array<{ value: TaskStatus | ''; label: string }> = [
  { value: '', label: 'All statuses' },
  { value: 'Todo', label: 'To do' },
  { value: 'InProgress', label: 'In progress' },
  { value: 'Done', label: 'Done' },
]

const priorityOptions: Array<{ value: TaskPriority | ''; label: string }> = [
  { value: '', label: 'All priorities' },
  { value: 'Low', label: 'Low' },
  { value: 'Medium', label: 'Medium' },
  { value: 'High', label: 'High' },
]

export function TaskListPage() {
  const { user } = useAuth()
  const isAdmin = user?.roles.includes('Admin') ?? false

  const [status, setStatus] = useState<TaskStatus | ''>('')
  const [priority, setPriority] = useState<TaskPriority | ''>('')
  const [categoryId, setCategoryId] = useState('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)

  const categories = useQuery({
    queryKey: ['categories'],
    queryFn: categoriesApi.list,
  })

  const filters: TaskListQuery = {
    status: status || undefined,
    priority: priority || undefined,
    categoryId: categoryId || undefined,
    search: search || undefined,
    page,
    pageSize: 25,
    sortBy: 'createdAt',
    sortDir: 'desc',
  }

  const tasks = useQuery({
    queryKey: ['tasks', filters],
    queryFn: () => tasksApi.list(filters),
    placeholderData: keepPreviousData,
  })

  const items = tasks.data?.items ?? []
  const totalCount = tasks.data?.totalCount ?? 0
  const pageCount = tasks.data ? Math.max(1, Math.ceil(tasks.data.totalCount / 25)) : 1

  function resetToFirstPage() {
    setPage(1)
  }

  return (
    <>
      <PageHeader title="Tasks" description="Everything on your board, in one list.">
        <div className="flex flex-wrap items-center gap-3">
          <Link to="/tasks/categories" className={buttonStyles('secondary')}>
            Categories
          </Link>
          <Link to="/tasks/new" className={buttonStyles('primary')}>
            <Plus aria-hidden="true" className="size-4" strokeWidth={1.8} />
            New task
          </Link>
        </div>
      </PageHeader>

      <form
        aria-label="Task filters"
        className="mt-8 grid gap-3 border-b border-line pb-5 sm:grid-cols-[1fr_10rem_10rem]"
        onSubmit={(event) => event.preventDefault()}
      >
        <div className="grid gap-1">
          <label htmlFor="task-search" className="text-xs font-medium text-muted">
            Search
          </label>
          <input
            id="task-search"
            type="search"
            placeholder="Search title or description"
            value={search}
            onChange={(event) => {
              setSearch(event.target.value)
              resetToFirstPage()
            }}
            className="h-10 w-full rounded-sm border border-line bg-surface px-3 text-[15px] text-ink placeholder:text-muted hover:border-line-strong focus:border-accent focus:outline-none focus:ring-2 focus:ring-accent/15"
          />
        </div>
        <div className="grid gap-1">
          <label htmlFor="task-status" className="text-xs font-medium text-muted">
            Status
          </label>
          <Select
            id="task-status"
            value={status}
            onChange={(event) => {
              setStatus(event.target.value as TaskStatus | '')
              resetToFirstPage()
            }}
          >
            {statusOptions.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </Select>
        </div>
        <div className="grid gap-1">
          <label htmlFor="task-priority" className="text-xs font-medium text-muted">
            Priority
          </label>
          <Select
            id="task-priority"
            value={priority}
            onChange={(event) => {
              setPriority(event.target.value as TaskPriority | '')
              resetToFirstPage()
            }}
          >
            {priorityOptions.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </Select>
        </div>
        {isAdmin || (categories.data?.length ?? 0) > 0 ? (
          <div className="grid gap-1 sm:col-span-3">
            <label htmlFor="task-category" className="text-xs font-medium text-muted">
              Category
            </label>
            <Select
              id="task-category"
              className="sm:w-64"
              value={categoryId}
              onChange={(event) => {
                setCategoryId(event.target.value)
                resetToFirstPage()
              }}
            >
              <option value="">All categories</option>
              {categories.data?.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </Select>
          </div>
        ) : null}
      </form>

      {tasks.isLoading ? (
        <p className="border-b border-line py-10 text-sm text-muted" role="status">
          Loading tasks
        </p>
      ) : tasks.isError ? (
        <div className="mt-6 border border-urgent/25 bg-urgent-soft px-3 py-2.5 text-sm text-urgent">
          The tasks could not load.{' '}
          <button type="button" onClick={() => tasks.refetch()} className="underline">
            Retry
          </button>
        </div>
      ) : items.length === 0 ? (
        <div className="border-b border-line py-12">
          <p className="text-lg font-medium">No tasks match.</p>
          <p className="mt-2 max-w-[56ch] text-sm leading-relaxed text-muted">
            When you add a task, it will appear here with its status, priority, category, and due
            date.
          </p>
        </div>
      ) : (
        <div className="border-b border-line">
          <table className="w-full text-left text-sm">
            <caption className="sr-only">Tasks</caption>
            <thead>
              <tr className="border-b border-line text-xs text-muted">
                <th scope="col" className="py-2.5 pr-4 font-medium">Title</th>
                <th scope="col" className="py-2.5 pr-4 font-medium">Status</th>
                <th scope="col" className="py-2.5 pr-4 font-medium">Priority</th>
                <th scope="col" className="py-2.5 pr-4 font-medium">Category</th>
                <th scope="col" className="py-2.5 pr-4 font-medium">Assignee</th>
                <th scope="col" className="py-2.5 font-medium">Due</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {items.map((task) => (
                <tr key={task.id} className="transition-colors hover:bg-surface/70">
                  <td className="py-3 pr-4">
                    <Link
                      to={`/tasks/${task.id}`}
                      className="font-medium text-ink underline-offset-4 hover:underline"
                    >
                      {task.title}
                    </Link>
                  </td>
                  <td className="py-3 pr-4 text-muted">
                    {task.status === 'Done' ? 'Done' : task.status === 'InProgress' ? 'In progress' : 'To do'}
                  </td>
                  <td className="py-3 pr-4">
                    <span
                      className={
                        task.priority === 'High'
                          ? 'text-urgent'
                          : task.priority === 'Medium'
                            ? 'text-warning'
                            : 'text-muted'
                      }
                    >
                      {task.priority}
                    </span>
                  </td>
                  <td className="py-3 pr-4 text-muted">{task.categoryName ?? "-"}</td>
                  <td className="py-3 pr-4 text-muted">
                    {task.assigneeName ?? task.assigneeEmail ?? "-"}
                  </td>
                  <td className="py-3 tabular text-muted">{formatDate(task.dueDateUtc)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {totalCount > 0 ? (
        <nav aria-label="Task pages" className="flex items-center justify-between pt-5">
          <p className="text-sm text-muted tabular">
            {totalCount} {totalCount === 1 ? 'task' : 'tasks'}
          </p>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setPage((current) => Math.max(1, current - 1))}
              disabled={page <= 1}
              className={buttonStyles('secondary')}
            >
              Previous
            </button>
            <span className="text-sm text-muted tabular">
              Page {page} of {pageCount}
            </span>
            <button
              type="button"
              onClick={() => setPage((current) => current + 1)}
              disabled={page >= pageCount}
              className={buttonStyles('secondary')}
            >
              Next
            </button>
          </div>
        </nav>
      ) : null}
    </>
  )
}
