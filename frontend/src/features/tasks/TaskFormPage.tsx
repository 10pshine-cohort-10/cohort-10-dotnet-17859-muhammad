import { zodResolver } from '@hookform/resolvers/zod'
import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { z } from 'zod'
import { PageHeader } from '../../components/PageHeader'
import { Alert } from '../../components/ui/Alert'
import { Button } from '../../components/ui/Button'
import { Field, Input } from '../../components/ui/Field'
import { buttonStyles } from '../../components/ui/button-styles'
import { Select } from '../../components/ui/Select'
import { TextArea } from '../../components/ui/TextArea'
import { ApiError, categoriesApi, tasksApi, usersApi } from '../../lib/api'
import { toDateTimeLocal } from '../../lib/format'
import type { TaskInput } from '../../lib/types'
import { useAuth } from '../auth/useAuth'

const taskSchema = z.object({
  title: z.string().min(1, 'Enter a title').max(200, 'Keep the title under 200 characters'),
  description: z.string().max(4000, 'Keep the description under 4000 characters'),
  status: z.enum(['Todo', 'InProgress', 'Done']),
  priority: z.enum(['Low', 'Medium', 'High']),
  categoryId: z.string(),
  assigneeId: z.string(),
  dueDate: z.string(),
})

type TaskFormValues = z.infer<typeof taskSchema>

const emptyValues: TaskFormValues = {
  title: '',
  description: '',
  status: 'Todo',
  priority: 'Medium',
  categoryId: '',
  assigneeId: '',
  dueDate: '',
}

export function TaskFormPage() {
  const { id } = useParams()
  const isEdit = Boolean(id)
  const navigate = useNavigate()
  const { user } = useAuth()
  const isAdmin = user?.roles.includes('Admin') ?? false

  const [formError, setFormError] = useState<string | null>(null)
  const [conflict, setConflict] = useState(false)

  const categories = useQuery({ queryKey: ['categories'], queryFn: categoriesApi.list })
  const assignable = useQuery({
    queryKey: ['users', 'assignable'],
    queryFn: usersApi.assignable,
    enabled: isAdmin,
  })
  const task = useQuery({
    queryKey: ['task', id],
    queryFn: () => tasksApi.get(id!),
    enabled: isEdit,
  })

  const {
    register,
    handleSubmit,
    setError,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<TaskFormValues>({
    resolver: zodResolver(taskSchema),
    defaultValues: emptyValues,
  })

  useEffect(() => {
    if (isEdit && task.data) {
      reset({
        title: task.data.title,
        description: task.data.description ?? '',
        status: task.data.status,
        priority: task.data.priority,
        categoryId: task.data.categoryId ?? '',
        assigneeId: task.data.assigneeId ?? '',
        dueDate: task.data.dueDateUtc ? toDateTimeLocal(task.data.dueDateUtc) : '',
      })
    }
  }, [isEdit, task.data, reset])

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    setConflict(false)

    const input: TaskInput = {
      title: values.title,
      description: values.description || null,
      status: values.status,
      priority: values.priority,
      categoryId: values.categoryId || null,
      assigneeId: values.assigneeId || null,
      dueDateUtc: values.dueDate ? new Date(values.dueDate).toISOString() : null,
    }

    try {
      if (isEdit && id) {
        const updated = await tasksApi.update(id, { ...input, rowVersion: task.data!.rowVersion })
        navigate(`/tasks/${updated.id}`)
      } else {
        const created = await tasksApi.create(input)
        navigate(`/tasks/${created.id}`)
      }
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        setConflict(true)
        return
      }

      if (error instanceof ApiError && error.fieldErrors) {
        for (const [name, messages] of Object.entries(error.fieldErrors)) {
          if (name === 'title' || name === 'description') {
            setError(name, { message: messages[0] })
          }
        }
      }

      setFormError(error instanceof ApiError ? error.message : 'The task could not be saved. Try again.')
    }
  })

  if (isEdit && task.isPending) {
    return (
      <p className="border-b border-line py-10 text-sm text-muted" role="status">
        Loading task
      </p>
    )
  }

  if (isEdit && task.isError) {
    return (
      <div className="max-w-[420px]">
        <Alert>The task could not be loaded. It may have been deleted.</Alert>
        <Link to="/tasks" className={buttonStyles('secondary', 'mt-6')}>
          Back to tasks
        </Link>
      </div>
    )
  }

  return (
    <div className="mx-auto max-w-[560px]">
      <PageHeader
        title={isEdit ? 'Edit task' : 'New task'}
        description={
          isEdit
            ? 'Update the task. Your version is checked against other edits.'
            : 'What needs doing? You can change everything later.'
        }
      />

      {conflict ? (
        <div className="mt-6">
          <Alert>This task changed elsewhere. Reload to get the latest version before editing.</Alert>
          <div className="mt-3 flex gap-3">
            <Button variant="secondary" onClick={() => task.refetch()}>
              Reload
            </Button>
            <Link to={`/tasks/${id}`} className={buttonStyles('ghost')}>
              View task
            </Link>
          </div>
        </div>
      ) : null}

      <form onSubmit={onSubmit} noValidate className="mt-8 grid gap-5">
        {formError ? <Alert>{formError}</Alert> : null}

        <Field label="Title" htmlFor="title" error={errors.title?.message}>
          <Input
            id="title"
            placeholder="What needs doing?"
            aria-invalid={Boolean(errors.title)}
            {...register('title')}
          />
        </Field>

        <Field label="Description" htmlFor="description" error={errors.description?.message}>
          <TextArea
            id="description"
            placeholder="Optional details"
            aria-invalid={Boolean(errors.description)}
            {...register('description')}
          />
        </Field>

        <div className="grid gap-5 sm:grid-cols-2">
          <Field label="Status" htmlFor="status" error={errors.status?.message}>
            <Select id="status" {...register('status')}>
              <option value="Todo">To do</option>
              <option value="InProgress">In progress</option>
              <option value="Done">Done</option>
            </Select>
          </Field>

          <Field label="Priority" htmlFor="priority" error={errors.priority?.message}>
            <Select id="priority" {...register('priority')}>
              <option value="Low">Low</option>
              <option value="Medium">Medium</option>
              <option value="High">High</option>
            </Select>
          </Field>
        </div>

        <div className="grid gap-5 sm:grid-cols-2">
          <Field label="Category" htmlFor="categoryId" hint="Categories are created on the Categories page.">
            <Select id="categoryId" {...register('categoryId')}>
              <option value="">No category</option>
              {categories.data?.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </Select>
          </Field>

          <Field label="Due date" htmlFor="dueDate" error={errors.dueDate?.message}>
            <Input id="dueDate" type="datetime-local" {...register('dueDate')} />
          </Field>
        </div>

        <Field
          label="Assignee"
          htmlFor="assigneeId"
          hint={isAdmin ? undefined : 'You can assign tasks to yourself.'}
        >
          <Select id="assigneeId" {...register('assigneeId')}>
            <option value="">Unassigned</option>
            {isAdmin ? (
              assignable.data?.map((person) => (
                <option key={person.id} value={person.id}>
                  {person.displayName} ({person.email})
                </option>
              ))
            ) : (
              <option value={user?.id ?? ''}>Me</option>
            )}
          </Select>
        </Field>

        <div className="flex flex-wrap items-center gap-3 border-t border-line pt-5">
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? 'Saving' : isEdit ? 'Save changes' : 'Create task'}
          </Button>
          <Link
            to={isEdit ? `/tasks/${id}` : '/tasks'}
            className={buttonStyles('ghost')}
          >
            Cancel
          </Link>
        </div>
      </form>
    </div>
  )
}
