export interface PageResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface TocNode {
  text?: string | null
  href?: string | null
  tags?: string[] | null
  nodes?: TocNode[] | null
}

export interface PostResponse {
  id: string
  title: string
  language?: string | null
  slug?: string | null
  status?: string | null
  isPublish: boolean
  summary?: string | null
  content?: string | null
  coverUrl?: string | null
  coverHidden?: boolean
  coverFit?: "contain" | "cover"
  coverImages?: { url: string; alt: string }[]
  path?: string | null
  creationTime: string
  lastUpdateTime: string
  categoryId: number
  categoryName?: string | null
  categories?: string | null
  toc?: TocNode[] | null
}

export interface PublishedPostSummary {
  id: string
  title: string
  slug?: string | null
  summary?: string | null
  content?: string | null
  creationTime: string
  lastUpdateTime: string
  categoryId: number
  categoryName?: string | null
  isPublish: boolean
}

export interface CategoryNodeResponse {
  id: number
  text: string
  href: string
  tags: string[]
  nodes?: CategoryNodeResponse[] | null
}

export interface FeaturedCategoryResponse {
  id: number
  categoryId: number
  name: string
  description: string
  iconCssClass: string
}

export interface PhotoResponse {
  id: string
  title: string
  location: string
  filePath: string
  width: number
  height: number
  createTime: string
}

export interface LinkResponse {
  id: number
  name: string
  description?: string | null
  url: string
  visible: boolean
}

export interface HomeResponse {
  chartVisible: boolean
  randomPhotoVisible: boolean
  randomPhoto?: PhotoResponse | null
  topPost?: PublishedPostSummary | null
  featuredPosts: PublishedPostSummary[]
  featuredPhotos: PhotoResponse[]
  featuredCategories: FeaturedCategoryResponse[]
  links: LinkResponse[]
}

export interface SiteOverviewResponse {
  postsCount: number
  categoriesCount: number
  photosCount: number
  featuredPostsCount: number
  featuredCategoriesCount: number
  featuredPhotosCount: number
}

export interface SearchResultResponse {
  id: string
  title: string
  highlightedTitle: string
  highlightedSnippet: string
  slug?: string | null
  lastUpdateTime: string
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
}

export class ApiError extends Error {
  status: number
  problem?: ProblemDetails

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message)
    this.name = "ApiError"
    this.status = status
    this.problem = problem
  }
}

export interface ListPostsQuery {
  page?: number
  pageSize?: number
  search?: string
  categoryId?: number
  sortBy?: string
  sortType?: "asc" | "desc"
  includeDescendants?: boolean
}

export interface ListPhotosQuery {
  page?: number
  pageSize?: number
}

export interface SearchQuery {
  keyword: string
  page?: number
  pageSize?: number
}

export interface CategoryWordCloudItem {
  id: number
  name: string
  count: number
}

export interface CommentResponse {
  id: string
  parentId?: string | null
  threadRootId: string
  postId: string
  content: string
  visible: boolean
  isNeedAudit: boolean
  reason?: string | null
  createdTime: string
  displayName: string
  /** @deprecated Prefer displayName; kept for compatibility. */
  anonymousUserName?: string | null
  url?: string | null
  authorKind: string
  replyToId?: string | null
  replyToDisplayName?: string | null
  placeholder?: boolean
  replyTotalCount?: number
  hasMoreReplies?: boolean
  /** Flat replies under a thread root. */
  replies?: CommentResponse[] | null
  /** @deprecated Nested tree removed; always null. */
  comments?: CommentResponse[] | null
}

export interface CommentThreadsResponse {
  items: CommentResponse[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  publicCommentCount: number
}

export interface CommentCreateRequest {
  postId: string
  parentId?: string | null
  content: string
  userName: string
  email?: string | null
  url?: string | null
  notifyOnReply?: boolean
}

export interface CommentCreateResult {
  comment: CommentResponse
  message: string
}

export interface LinkExchangeApplicationRequest {
  name: string
  description?: string
  url: string
  webMaster: string
  email: string
}

export interface PostTranslationResponse {
  id: string
  postId: string
  language: string
  title: string
  summary?: string | null
  content?: string | null
}
