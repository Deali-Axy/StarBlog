"use client"

import { useI18n } from "@/components/app-providers"

import { RefreshCw, Reply } from "lucide-react"
import { FormEvent, createContext, useContext, useMemo, useState, useSyncExternalStore, type ReactNode } from "react"
import { toast } from "sonner"

import { Avatar, AvatarFallback } from "@/components/ui/avatar"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Textarea } from "@/components/ui/textarea"
import { useComments, useCreateComment, useLoadMoreReplies } from "@/features/comments/api"
import { ApiError, type CommentResponse } from "@/lib/api/types"
import { formatDate } from "@/lib/format"
import { getAuthorInitials } from "@/lib/site"
import { headingClassName } from "@/lib/styles"
import { cn } from "@/lib/utils"

const PROFILE_KEY = "starblog.comment.profile"

interface StoredProfile {
  userName: string
  email: string
  url: string
}

const emptyProfile: StoredProfile = { userName: "", email: "", url: "" }

let cachedProfileRaw: string | null = null
let cachedProfile = emptyProfile

function readProfile(): StoredProfile {
  if (typeof window === "undefined") return emptyProfile
  try {
    const raw = localStorage.getItem(PROFILE_KEY)
    if (raw === cachedProfileRaw) return cachedProfile
    cachedProfileRaw = raw
    if (!raw) return (cachedProfile = emptyProfile)
    const parsed = JSON.parse(raw) as Partial<StoredProfile>
    return (cachedProfile = {
      userName: parsed.userName ?? "",
      email: parsed.email ?? "",
      url: parsed.url ?? "",
    })
  } catch {
    return (cachedProfile = emptyProfile)
  }
}

function subscribeProfile(onChange: () => void) {
  window.addEventListener("storage", onChange)
  window.addEventListener("starblog-comment-profile", onChange)
  return () => {
    window.removeEventListener("storage", onChange)
    window.removeEventListener("starblog-comment-profile", onChange)
  }
}

function saveProfile(profile: StoredProfile) {
  localStorage.setItem(PROFILE_KEY, JSON.stringify(profile))
  window.dispatchEvent(new Event("starblog-comment-profile"))
}

function commentDisplayName(comment: CommentResponse, fallback: string) {
  if (comment.placeholder) return fallback
  return comment.displayName || comment.anonymousUserName || fallback
}

function ReplyBody({
  comment,
  onReply,
  hiddenLabel,
}: {
  comment: CommentResponse
  onReply: (comment: CommentResponse) => void
  hiddenLabel: string
}) {
  const { t } = useI18n()
  const name = commentDisplayName(comment, t.anonymous)
  const pending = !comment.visible || comment.isNeedAudit
  return (
    <div className="flex gap-3">
      <Avatar className="size-8">
        <AvatarFallback>{getAuthorInitials(name)}</AvatarFallback>
      </Avatar>
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <p className="text-sm font-medium">{name}</p>
          {comment.replyToDisplayName ? (
            <span className="text-xs text-muted-foreground">
              {t.replyTo} @{comment.replyToDisplayName === "已隐藏用户" ? hiddenLabel : comment.replyToDisplayName}
            </span>
          ) : null}
          {pending ? <Badge variant="secondary">{t.pending}</Badge> : null}
          <span className="text-xs text-muted-foreground">{formatDate(comment.createdTime, "YYYY-MM-DD HH:mm")}</span>
        </div>
        <p className="mt-1 whitespace-pre-wrap text-sm leading-relaxed">{comment.content}</p>
        {!pending ? (
          <Button variant="ghost" size="sm" className="mt-1 h-7 px-2 text-xs" onClick={() => onReply(comment)}>
            <Reply />
            {t.reply}
          </Button>
        ) : null}
      </div>
    </div>
  )
}

function ThreadItem({
  thread,
  pendingReplies,
  onReply,
}: {
  thread: CommentResponse
  pendingReplies: CommentResponse[]
  onReply: (comment: CommentResponse) => void
}) {
  const { t } = useI18n()
  const loadMore = useLoadMoreReplies(thread.id)
  const [extraReplies, setExtraReplies] = useState<CommentResponse[]>([])
  const [page, setPage] = useState(1)

  const serverReplies = thread.replies ?? []
  const mergedReplies = useMemo(() => {
    const byId = new Map<string, CommentResponse>()
    for (const reply of [...serverReplies, ...extraReplies, ...pendingReplies]) {
      byId.set(reply.id, reply)
    }
    return [...byId.values()].sort((a, b) => a.createdTime.localeCompare(b.createdTime))
  }, [serverReplies, extraReplies, pendingReplies])

  const name = commentDisplayName(thread, t.hiddenComment)
  const pendingRoot = !thread.placeholder && (!thread.visible || thread.isNeedAudit)
  const hasMore = Boolean(thread.hasMoreReplies) && extraReplies.length + serverReplies.length < (thread.replyTotalCount ?? 0)

  async function handleLoadMore() {
    const nextPage = page + 1
    try {
      const result = await loadMore.mutateAsync(nextPage)
      setExtraReplies((items) => {
        const seen = new Set(items.map((item) => item.id))
        for (const reply of serverReplies) seen.add(reply.id)
        return [...items, ...result.items.filter((item) => !seen.has(item.id))]
      })
      setPage(nextPage)
    } catch (error) {
      toast.error(error instanceof ApiError ? error.message : t.commentsLoadFailed)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex gap-3">
        <Avatar className="size-10">
          <AvatarFallback>{getAuthorInitials(name)}</AvatarFallback>
        </Avatar>
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <p className="font-medium">{name}</p>
            {thread.placeholder ? <Badge variant="outline">{t.hiddenComment}</Badge> : null}
            {pendingRoot ? <Badge variant="secondary">{t.pending}</Badge> : null}
            {!thread.placeholder ? (
              <span className="text-xs text-muted-foreground">{formatDate(thread.createdTime, "YYYY-MM-DD HH:mm")}</span>
            ) : null}
          </div>
          {!thread.placeholder ? (
            <>
              {thread.url ? (
                <a
                  href={thread.url}
                  target="_blank"
                  rel="nofollow ugc noopener noreferrer"
                  className="text-xs text-muted-foreground underline-offset-2 hover:underline"
                >
                  {thread.url.replace(/^https?:\/\//i, "")}
                </a>
              ) : null}
              <p className="mt-2 whitespace-pre-wrap text-sm leading-relaxed">{thread.content}</p>
              {!pendingRoot ? (
                <Button variant="ghost" size="sm" className="mt-1 h-7 px-2 text-xs" onClick={() => onReply(thread)}>
                  <Reply />
                  {t.reply}
                </Button>
              ) : null}
            </>
          ) : (
            <p className="mt-2 text-sm text-muted-foreground">{t.hiddenComment}</p>
          )}
        </div>
      </div>

      {mergedReplies.length > 0 ? (
        <div className="ml-6 space-y-4 border-l border-border/70 pl-4">
          {mergedReplies.map((reply) => (
            <ReplyBody key={reply.id} comment={reply} onReply={onReply} hiddenLabel={t.hiddenComment} />
          ))}
          {hasMore ? (
            <Button type="button" variant="outline" size="sm" disabled={loadMore.isPending} onClick={() => void handleLoadMore()}>
              {t.loadMoreReplies}
            </Button>
          ) : null}
        </div>
      ) : null}
    </div>
  )
}

function useCommentSession({ postId }: { postId: string }) {
  const { locale, t } = useI18n()
  const commentsQuery = useComments(postId)
  const createComment = useCreateComment(postId)
  const storedProfile = useSyncExternalStore(subscribeProfile, readProfile, () => emptyProfile)
  const [draft, setDraft] = useState<StoredProfile | null>(null)
  const profile = draft ?? storedProfile
  const setProfile = (updater: (current: StoredProfile) => StoredProfile) => {
    setDraft((current) => updater(current ?? storedProfile))
  }
  const [expanded, setExpanded] = useState(false)
  const [content, setContent] = useState("")
  const [notifyOnReply, setNotifyOnReply] = useState(false)
  const [replyTo, setReplyTo] = useState<CommentResponse | null>(null)
  const [pending, setPending] = useState<CommentResponse[]>([])

  const threads = commentsQuery.data?.items ?? []
  const publicCommentCount = commentsQuery.data?.publicCommentCount ?? 0

  const pendingByRoot = useMemo(() => {
    const map = new Map<string, CommentResponse[]>()
    const publishedIds = new Set<string>()
    for (const thread of threads) {
      publishedIds.add(thread.id)
      for (const reply of thread.replies ?? []) publishedIds.add(reply.id)
    }
    for (const item of pending) {
      if (publishedIds.has(item.id)) continue
      const rootId = item.threadRootId || item.parentId || item.id
      const list = map.get(rootId) ?? []
      list.push(item)
      map.set(rootId, list)
    }
    return map
  }, [pending, threads])

  const pendingRoots = useMemo(() => {
    const publishedIds = new Set(threads.map((thread) => thread.id))
    return pending.filter((item) => !item.parentId && !publishedIds.has(item.id))
  }, [pending, threads])

  const displayThreads = useMemo(() => [...threads, ...pendingRoots], [threads, pendingRoots])

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (!profile.userName.trim() || !content.trim()) {
      toast.error(t.commentRequired)
      return
    }
    if (notifyOnReply && !profile.email.trim()) {
      toast.error(t.emailRequired)
      return
    }
    try {
      const result = await createComment.mutateAsync({
        postId,
        parentId: replyTo?.id,
        content: content.trim(),
        userName: profile.userName.trim(),
        email: profile.email.trim() || null,
        url: profile.url.trim() || null,
        notifyOnReply,
      })
      saveProfile(profile)
      setDraft(null)
      setContent("")
      setReplyTo(null)
      if (notifyOnReply) {
        toast.message(t.notifyOnReply, { description: t.notifyOnReplyHint })
      }
      if (!result.comment.visible || result.comment.isNeedAudit) {
        setPending((items) => [result.comment, ...items.filter((item) => item.id !== result.comment.id)])
        toast.message(t.pending, { description: t.commentPending })
      } else {
        toast.success(t.commentPublished)
        setPending((items) => items.filter((item) => item.id !== result.comment.id))
      }
    } catch (error) {
      toast.error(locale === "zh" && error instanceof ApiError ? error.message : t.publishFailed)
    }
  }

  return {
    expanded,
    setExpanded,
    t,
    commentsQuery,
    createComment,
    profile,
    setProfile,
    content,
    setContent,
    notifyOnReply,
    setNotifyOnReply,
    replyTo,
    setReplyTo,
    displayThreads,
    pendingByRoot,
    publicCommentCount,
    handleSubmit,
  }
}

const CommentSessionContext = createContext<ReturnType<typeof useCommentSession> | null>(null)

export function CommentSessionProvider({ postId, children }: { postId: string; children: ReactNode }) {
  const session = useCommentSession({ postId })
  return <CommentSessionContext.Provider value={session}>{children}</CommentSessionContext.Provider>
}

export function useCommentSessionState() {
  const session = useContext(CommentSessionContext)
  if (!session) throw new Error("Comment session is required")
  return session
}

export function CommentSection() {
  const session = useCommentSessionState()
  const {
    expanded,
    setExpanded,
    t,
    commentsQuery,
    createComment,
    profile,
    setProfile,
    content,
    setContent,
    notifyOnReply,
    setNotifyOnReply,
    replyTo,
    setReplyTo,
    displayThreads,
    pendingByRoot,
    publicCommentCount,
    handleSubmit,
  } = session

  return (
    <section
      id="article-comments"
      data-article-comments
      tabIndex={-1}
      aria-labelledby="article-comments-title"
      className="mt-10 scroll-mt-[calc(var(--blog-header-height)+1.5rem)] border-t border-border/70 pt-8 outline-none"
    >
      <div className="mb-8 flex items-end justify-between">
        <h2 id="article-comments-title" className={cn(headingClassName, "text-xl")}>
          {t.discussion}
        </h2>
        <span className="text-sm text-muted-foreground">{t.commentCount(publicCommentCount)}</span>
      </div>
      <div className="space-y-8">
        <form data-comment-form className="space-y-3" onSubmit={handleSubmit}>
          <Textarea
            aria-label={t.commentPlaceholder}
            placeholder={t.commentPlaceholder}
            maxLength={5000}
            value={content}
            onFocus={() => setExpanded(true)}
            onChange={(event) => setContent(event.target.value)}
            required
          />
          <div hidden={!expanded && !replyTo} className="space-y-3">
            <div className="grid gap-3 md:grid-cols-3">
              <Input
                aria-label={t.nickname}
                placeholder={t.nickname}
                value={profile.userName}
                onChange={(event) => setProfile((current) => ({ ...current, userName: event.target.value }))}
                required
                maxLength={64}
              />
              <Input
                type="email"
                aria-label={t.emailAddress}
                placeholder={t.emailAddress}
                value={profile.email}
                onChange={(event) => setProfile((current) => ({ ...current, email: event.target.value }))}
              />
              <Input
                aria-label={t.optionalUrl}
                placeholder={t.optionalUrl}
                value={profile.url}
                onChange={(event) => setProfile((current) => ({ ...current, url: event.target.value }))}
              />
            </div>
            <label className="flex cursor-pointer items-start gap-2 text-sm">
              <input
                type="checkbox"
                className="mt-1 size-4 rounded border-border"
                checked={notifyOnReply}
                onChange={(event) => setNotifyOnReply(event.target.checked)}
              />
              <span>
                <span className="font-medium">{t.notifyOnReply}</span>
                <span className="mt-0.5 block text-xs text-muted-foreground">{t.notifyOnReplyHint}</span>
              </span>
            </label>
            <p className="text-xs text-muted-foreground">{t.commentHint}</p>
            {replyTo ? (
              <div className="flex items-center gap-2 text-sm">
                <span className="text-muted-foreground">{t.reply}</span>
                <Badge variant="secondary">@{commentDisplayName(replyTo, t.anonymous)}</Badge>
                <Button type="button" variant="ghost" size="sm" onClick={() => setReplyTo(null)}>
                  {t.cancel}
                </Button>
              </div>
            ) : null}
            <div className="flex justify-between">
              <Button type="button" variant="outline" onClick={() => void commentsQuery.refetch()} disabled={commentsQuery.isFetching}>
                <RefreshCw />
                {t.refresh}
              </Button>
              <Button type="submit" disabled={createComment.isPending}>
                {t.publish}
              </Button>
            </div>
          </div>
        </form>

        {commentsQuery.isLoading ? (
          <p className="text-sm text-muted-foreground">{t.loadingComments}</p>
        ) : commentsQuery.isError ? (
          <div className="flex flex-col items-center gap-3 py-8">
            <p className="text-sm text-destructive">{t.commentsLoadFailed}</p>
            <Button type="button" variant="outline" onClick={() => void commentsQuery.refetch()}>
              {t.retry}
            </Button>
          </div>
        ) : displayThreads.length === 0 ? (
          <p className="py-8 text-center text-sm text-muted-foreground">{t.noDiscussion}</p>
        ) : (
          <div className="space-y-6">
            {displayThreads.map((thread) => (
              <ThreadItem
                key={thread.id}
                thread={thread}
                pendingReplies={pendingByRoot.get(thread.id) ?? []}
                onReply={(target) => {
                  setReplyTo(target)
                  setExpanded(true)
                  document.querySelector<HTMLTextAreaElement>("[data-comment-form] textarea")?.focus()
                }}
              />
            ))}
          </div>
        )}
      </div>
    </section>
  )
}
