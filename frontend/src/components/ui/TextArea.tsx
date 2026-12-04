import { clsx } from 'clsx'
import type { ComponentProps } from 'react'

export function TextArea({ className, rows = 4, ...props }: ComponentProps<'textarea'>) {
  return (
    <textarea
      rows={rows}
      className={clsx(
        'w-full rounded-sm border border-line bg-surface px-3 py-2 text-[15px] text-ink transition-colors placeholder:text-muted hover:border-line-strong focus:border-accent focus:outline-none focus:ring-2 focus:ring-accent/15',
        className,
      )}
      {...props}
    />
  )
}
