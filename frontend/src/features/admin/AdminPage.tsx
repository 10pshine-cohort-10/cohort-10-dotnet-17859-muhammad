import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { PageHeader } from '../../components/PageHeader'
import { Alert } from '../../components/ui/Alert'
import { Button } from '../../components/ui/Button'
import { Select } from '../../components/ui/Select'
import { ApiError, adminApi } from '../../lib/api'
import { formatDateTime } from '../../lib/format'
import type { AdminAuditEntry, AdminUser, Role } from '../../lib/types'
import { useAuth } from '../auth/useAuth'

function errorMessage(error: unknown): string {
  return error instanceof ApiError
    ? error.message
    : 'That change did not go through. Try again.'
}

function describeAudit(entry: AdminAuditEntry): string {
  const target = entry.targetName || entry.targetEmail
  switch (entry.action) {
    case 'user_promoted':
      return `promoted ${target} to Admin`
    case 'user_demoted':
      return `moved ${target} to User`
    case 'user_activated':
      return `reactivated ${target}`
    case 'user_deactivated':
      return `deactivated ${target}`
    default:
      return `changed ${target}`
  }
}

export function AdminPage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const [actionError, setActionError] = useState<string | null>(null)

  const users = useQuery({
    queryKey: ['admin', 'users'],
    queryFn: adminApi.users,
  })

  const audit = useQuery({
    queryKey: ['admin', 'audit'],
    queryFn: () => adminApi.audit(50),
  })

  const usersById = useMemo(() => {
    const map = new Map<string, AdminUser>()
    for (const entry of users.data ?? []) map.set(entry.id, entry)
    return map
  }, [users.data])

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin'] })
  }

  const setRole = useMutation({
    mutationFn: ({ id, role }: { id: string; role: Role }) => adminApi.setRole(id, role),
    onMutate: () => setActionError(null),
    onSuccess: invalidate,
    onError: (error) => setActionError(errorMessage(error)),
  })

  const setActive = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      adminApi.setActive(id, isActive),
    onMutate: () => setActionError(null),
    onSuccess: invalidate,
    onError: (error) => setActionError(errorMessage(error)),
  })

  const busy = setRole.isPending || setActive.isPending

  return (
    <>
      <PageHeader
        title="Admin"
        description="Manage who can sign in and what they can do. Every change is recorded."
      />

      {actionError ? (
        <div className="mt-6">
          <Alert>{actionError}</Alert>
        </div>
      ) : null}

      <section className="mt-10" aria-labelledby="admin-people">
        <div className="flex items-end justify-between gap-4 border-b border-line pb-3">
          <h2 id="admin-people" className="text-xl font-semibold tracking-[-0.02em]">
            People
          </h2>
          <p className="text-sm text-muted tabular">
            {users.data?.length ?? 0} {(users.data?.length ?? 0) === 1 ? 'account' : 'accounts'}
          </p>
        </div>

        {users.isLoading ? (
          <p role="status" className="border-b border-line py-10 text-sm text-muted">
            Loading people
          </p>
        ) : users.isError ? (
          <div className="mt-6">
            <Alert>
              The account list could not load.{' '}
              <button type="button" onClick={() => users.refetch()} className="underline">
                Retry
              </button>
            </Alert>
          </div>
        ) : (
          <div className="overflow-x-auto border-b border-line">
            <table className="w-full min-w-[640px] text-left text-sm">
              <caption className="sr-only">Accounts and roles</caption>
              <thead>
                <tr className="border-b border-line text-xs text-muted">
                  <th scope="col" className="py-2.5 pr-4 font-medium">Person</th>
                  <th scope="col" className="py-2.5 pr-4 font-medium">Role</th>
                  <th scope="col" className="py-2.5 pr-4 font-medium">Status</th>
                  <th scope="col" className="py-2.5 font-medium">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-line">
                {(users.data ?? []).map((entry) => {
                  const isSelf = entry.id === user?.id
                  const role: Role = entry.roles.includes('Admin') ? 'Admin' : 'User'

                  return (
                    <tr key={entry.id} className="align-middle">
                      <td className="py-3 pr-4">
                        <p className="font-medium text-ink">
                          {entry.displayName}
                          {isSelf ? <span className="ml-2 text-xs text-muted">(you)</span> : null}
                        </p>
                        <p className="truncate text-xs text-muted">{entry.email}</p>
                      </td>
                      <td className="py-3 pr-4">
                        <Select
                          aria-label={`Role for ${entry.email}`}
                          value={role}
                          disabled={isSelf || busy}
                          onChange={(event) =>
                            setRole.mutate({
                              id: entry.id,
                              role: event.target.value as Role,
                            })
                          }
                          className="h-9 w-32"
                        >
                          <option value="User">User</option>
                          <option value="Admin">Admin</option>
                        </Select>
                      </td>
                      <td className="py-3 pr-4">
                        <span
                          className={
                            entry.isActive
                              ? 'inline-flex items-center gap-2 text-sm text-ink'
                              : 'inline-flex items-center gap-2 text-sm text-muted'
                          }
                        >
                          <span
                            aria-hidden="true"
                            className={
                              entry.isActive
                                ? 'size-1.5 bg-success'
                                : 'size-1.5 bg-line-strong'
                            }
                          />
                          {entry.isActive ? 'Active' : 'Deactivated'}
                        </span>
                      </td>
                      <td className="py-3 text-right">
                        <Button
                          variant={entry.isActive ? 'secondary' : 'ghost'}
                          className="h-9"
                          disabled={isSelf || busy}
                          onClick={() =>
                            setActive.mutate({ id: entry.id, isActive: !entry.isActive })
                          }
                        >
                          {entry.isActive ? 'Deactivate' : 'Reactivate'}
                        </Button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="mt-12" aria-labelledby="admin-audit">
        <div className="border-b border-line pb-3">
          <h2 id="admin-audit" className="text-xl font-semibold tracking-[-0.02em]">
            Recent changes
          </h2>
        </div>

        {audit.isLoading ? (
          <p role="status" className="border-b border-line py-10 text-sm text-muted">
            Loading the audit log
          </p>
        ) : audit.isError ? (
          <div className="mt-6">
            <Alert>
              The audit log could not load.{' '}
              <button type="button" onClick={() => audit.refetch()} className="underline">
                Retry
              </button>
            </Alert>
          </div>
        ) : (audit.data?.length ?? 0) === 0 ? (
          <p className="border-b border-line py-10 text-sm text-muted">
            No admin changes have been made yet.
          </p>
        ) : (
          <ol className="divide-y divide-line border-b border-line">
            {audit.data!.map((entry) => {
              const actor = usersById.get(entry.actorId)
              return (
                <li
                  key={entry.id}
                  className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 py-3"
                >
                  <p className="text-sm">
                    <span className="font-medium text-ink">
                      {actor?.displayName || entry.actorName || entry.actorEmail}
                    </span>{' '}
                    <span className="text-muted">{describeAudit(entry)}</span>
                  </p>
                  <time dateTime={entry.createdAtUtc} className="text-xs text-muted tabular">
                    {formatDateTime(entry.createdAtUtc)}
                  </time>
                </li>
              )
            })}
          </ol>
        )}
      </section>
    </>
  )
}
