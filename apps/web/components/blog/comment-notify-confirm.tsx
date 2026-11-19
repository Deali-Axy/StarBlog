"use client"

import { useI18n } from "@/components/app-providers"
import { useConfirmCommentNotification } from "@/features/comments/api"
import { ApiError } from "@/lib/api/types"
import { headingClassName } from "@/lib/styles"
import { cn } from "@/lib/utils"
import { useEffect, useRef, useState } from "react"

export function CommentNotifyConfirm({ token }: { token: string | null }) {
  const { locale, t } = useI18n()
  const confirm = useConfirmCommentNotification()
  const [message, setMessage] = useState<string | null>(null)
  const [failed, setFailed] = useState(false)
  const started = useRef(false)

  useEffect(() => {
    if (!token) {
      setFailed(true)
      setMessage(t.notifyConfirmMissingToken)
      return
    }
    if (started.current) return
    started.current = true
    void (async () => {
      try {
        const result = await confirm.mutateAsync(token)
        setMessage(result.message || t.notifyConfirmSuccess)
        setFailed(false)
      } catch (error) {
        setFailed(true)
        setMessage(locale === "zh" && error instanceof ApiError ? error.message : t.notifyConfirmFailed)
      }
    })()
  }, [confirm, locale, t, token])

  return (
    <main className="mx-auto flex min-h-[50vh] max-w-lg flex-col justify-center px-4 py-16">
      <h1 className={cn(headingClassName, "text-2xl")}>{t.notifyConfirmTitle}</h1>
      <p className={cn("mt-4 text-sm", failed ? "text-destructive" : "text-muted-foreground")}>
        {message ?? t.notifyConfirmPending}
      </p>
    </main>
  )
}
