import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { ChevronLeft } from 'lucide-react'
import { Link } from 'react-router'
import { PageHeader } from '../../components/PageHeader'
import { Alert } from '../../components/ui/Alert'
import { Button } from '../../components/ui/Button'
import { Input } from '../../components/ui/Field'
import { ApiError, categoriesApi } from '../../lib/api'
import type { TaskCategory } from '../../lib/types'

export function CategoriesPage() {
  const [name, setName] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [editingName, setEditingName] = useState('')
  const [deleteArmedId, setDeleteArmedId] = useState<string | null>(null)
  const [rowError, setRowError] = useState<string | null>(null)

  const categories = useQuery({ queryKey: ['categories'], queryFn: categoriesApi.list })

  async function handleCreate() {
    setFormError(null)
    try {
      await categoriesApi.create(name)
      setName('')
      await categories.refetch()
    } catch (error) {
      setFormError(
        error instanceof ApiError && error.code === 'duplicate_category'
          ? 'A category with that name already exists.'
          : error instanceof ApiError
            ? error.message
            : 'The category could not be created. Try again.',
      )
    }
  }

  async function handleRename(category: TaskCategory) {
    setRowError(null)
    try {
      await categoriesApi.rename(category.id, editingName)
      setEditingId(null)
      await categories.refetch()
    } catch {
      setRowError('The category could not be renamed. Try again.')
    }
  }

  async function handleDelete(category: TaskCategory) {
    setRowError(null)
    try {
      await categoriesApi.delete(category.id)
      setDeleteArmedId(null)
      await categories.refetch()
    } catch (error) {
      setDeleteArmedId(null)
      setRowError(
        error instanceof ApiError && error.code === 'category_in_use'
          ? `"${category.name}" still has tasks. Move them to another category first.`
          : 'The category could not be deleted. Try again.',
      )
    }
  }

  return (
    <>
      <Link to="/tasks" className="inline-flex items-center gap-1.5 text-sm text-muted hover:text-ink">
        <ChevronLeft aria-hidden="true" className="size-4" strokeWidth={1.8} />
        Back to tasks
      </Link>

      <div className="mt-4">
        <PageHeader
          title="Categories"
          description="Group related tasks. Each category is private to you."
        />
      </div>

      <form
        className="mt-8 flex flex-wrap items-end gap-3 border-b border-line pb-5"
        onSubmit={(event) => {
          event.preventDefault()
          handleCreate()
        }}
      >
        <div className="grid w-full max-w-[280px] gap-1">
          <label htmlFor="category-name" className="text-sm font-medium text-ink">
            New category
          </label>
          <Input
            id="category-name"
            placeholder="e.g. Home"
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </div>
        <Button type="submit" disabled={!name.trim()}>
          Add category
        </Button>
      </form>

      {formError ? (
        <div className="mt-4">
          <Alert>{formError}</Alert>
        </div>
      ) : null}

      {categories.isLoading ? (
        <p className="border-b border-line py-10 text-sm text-muted" role="status">
          Loading categories
        </p>
      ) : (categories.data?.length ?? 0) === 0 ? (
        <p className="border-b border-line py-10 text-sm text-muted">
          No categories yet. Add one above to start grouping tasks.
        </p>
      ) : (
        <ul className="divide-y divide-line border-b border-line">
          {categories.data?.map((category) => (
            <li key={category.id} className="flex flex-wrap items-center gap-3 py-3">
              {editingId === category.id ? (
                <>
                  <Input
                    aria-label="Category name"
                    className="max-w-[240px]"
                    value={editingName}
                    onChange={(event) => setEditingName(event.target.value)}
                    autoFocus
                  />
                  <Button
                    onClick={() => handleRename(category)}
                    disabled={!editingName.trim()}
                  >
                    Save
                  </Button>
                  <Button variant="ghost" onClick={() => setEditingId(null)}>
                    Cancel
                  </Button>
                </>
              ) : (
                <>
                  <span className="font-medium">{category.name}</span>
                  <span className="text-sm text-muted tabular">
                    {category.taskCount} {category.taskCount === 1 ? 'task' : 'tasks'}
                  </span>
                  <span className="ml-auto flex items-center gap-2">
                    <Button
                      variant="ghost"
                      onClick={() => {
                        setEditingId(category.id)
                        setEditingName(category.name)
                      }}
                    >
                      Rename
                    </Button>
                    {deleteArmedId === category.id ? (
                      <Button variant="danger" onClick={() => handleDelete(category)}>
                        Confirm delete
                      </Button>
                    ) : (
                      <Button variant="ghost" onClick={() => setDeleteArmedId(category.id)}>
                        Delete
                      </Button>
                    )}
                  </span>
                </>
              )}
              {rowError && deleteArmedId === null && editingId === null ? (
                <p className="w-full text-sm text-urgent">{rowError}</p>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
