import { clsx } from 'clsx'
import type { ComponentProps } from 'react'

export function Select({ className, children, ...props }: ComponentProps<'select'>) {
  return (
    <select
      className={clsx(
        'h-10 w-full rounded-sm border border-line bg-surface px-3 text-[15px] text-ink transition-colors hover:border-line-strong focus:border-accent focus:outline-none focus:ring-2 focus:ring-accent/15',
        className,
      )}
      {...props}
    >
      {children}
    </select>
  )
}
