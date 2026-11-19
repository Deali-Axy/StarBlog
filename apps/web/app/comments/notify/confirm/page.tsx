import type { Metadata } from "next"

import { CommentNotifyConfirm } from "@/components/blog/comment-notify-confirm"
import { getI18n } from "@/lib/i18n-server"
import { pageMetadata } from "@/lib/seo"

export async function generateMetadata(): Promise<Metadata> {
  const { locale, t } = await getI18n()
  return pageMetadata({
    locale,
    title: t.notifyConfirmTitle,
    description: t.notifyOnReplyHint,
    path: "/comments/notify/confirm",
  })
}

export default async function CommentNotifyConfirmPage({
  searchParams,
}: {
  searchParams: Promise<{ token?: string }>
}) {
  const params = await searchParams
  return <CommentNotifyConfirm token={params.token?.trim() || null} />
}
