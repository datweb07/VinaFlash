// Typed contracts khớp với OpenAPI của VinaFlash.Api (có thể sinh lại bằng `npm run gen:api`)

export type ContentStatus = 0 | 1 | 2; // 0 = Draft, 1 = Published, 2 = InReview

export type ExerciseType =
  | 0 // MultipleChoice
  | 1 // TranslateEnToVi
  | 2 // TranslateViToEn
  | 3 // WordOrder
  | 4 // FillBlank
  | 5 // ListenAndType
  | 6 // ListenChoose
  | 7 // MatchPairs
  | 8 // Speaking
  | 9 // ErrorCorrection
  | 10; // GuidedTranslation

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: UserProfile;
}

export interface AdminUserListItem {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  isLocked: boolean;
  totalXp: number;
  currentStreak: number;
  createdAt: string;
  lastActiveAt: string | null;
}

export interface AdminUserDetail {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  isLocked: boolean;
  createdAt: string;
  lastActiveAt: string | null;
  totalXp: number;
  currentStreak: number;
  longestStreak: number;
  dailyGoalXp: number;
  timeZoneId: string;
  completedLessonsCount: number;
  totalDecksCount: number;
  totalCardsCount: number;
  totalReviewsCount: number;
  recentAttempts: {
    id: string;
    lessonId: string;
    lessonTitle: string;
    correctCount: number;
    totalQuestions: number;
    xpAwarded: number;
    isPassed: boolean;
    completedAt: string;
  }[];
}

export interface AdminUserProfile {
  isLocked: boolean;
  isPermanentlyLocked: boolean;
  username: string;
  lockReason: string | null;
  lockoutEnd: string | null;
  wallet: { coins: number; gems: number } | null;
  plan: { tier: number; endsAtUtc: string | null; isTrial: boolean; unlimitedEnergy: boolean };
  energyRules: { enabled: boolean; max: number; lessonCost: number };
  energy: { balance: number; refilledOn: string; welcomeUntilUtc: string | null } | null;
  serverUtc: string;
}

export interface UserRestriction {
  id: string; behavior: string; reason: string; startsAtUtc: string; endsAtUtc: string | null;
  createdByAdminId: string; createdByName: string; revokedAtUtc: string | null; revokedByAdminId: string | null;
  revokedByName: string | null; revokeReason: string | null; status: "active" | "expired" | "revoked";
}

export interface UserWalletEntry {
  id: string; currency: number; amount: number; balanceAfter: number; reason: string; note: string | null; createdAt: string;
}
export interface UserEnergyEntry {
  id: string; amount: number; balanceAfter: number; reason: string; note: string | null; createdAt: string;
}
export interface UserPlanPeriod {
  id: string; tier: number; source: number; startsAtUtc: string; endsAtUtc: string; revokedAtUtc: string | null; note: string | null;
}
export interface UserInventoryEntry {
  id: string; shopItemId: string; code: string; name: string; category: number; quantity: number; expiresAtUtc: string | null;
  shopItemActive: boolean; shopItemDeleted: boolean; isDeleted: boolean; maxOwnedQuantity: number | null; version: string; serverUtc: string;
}
export interface UserLearningEntry {
  id: string; lessonId: string; lessonTitle: string; correctCount: number; totalQuestions: number; xpAwarded: number;
  isPassed: boolean; durationSeconds: number; completedAt: string;
}
export interface UserActivityEntry {
  id: string; date: string; xpEarned: number; lessonsCompleted: number; cardsReviewed: number;
}
export interface UserReportEntry {
  id: string; reporterUserId: string; reporterName: string; reportedUserId: string; reportedName: string;
  reason: string; details: string | null; status: string; createdAt: string; reviewedAtUtc: string | null;
}
export interface UserAiReportEntry {
  id: string; source: string; reason: string; aiText: string; askedText: string | null; status: string; createdAt: string; reviewedAtUtc: string | null;
}
export interface UserNotificationEntry {
  id: string; category: string; title: string; body: string; wasDeliveredPush: boolean; sentAtUtc: string; readAtUtc: string | null;
}
export interface UserAuditEntry {
  id: string; actorUserId: string; actorName: string; action: string; entityType: string; metadataJson: string | null; createdAt: string;
}

export interface AdminCourseListItem {
  id: string;
  slug: string;
  title: string;
  description: string | null;
  level: string;
  status: ContentStatus;
  sortOrder: number;
  coverImageUrl: string | null;
  unitCount: number;
  lessonCount: number;
  updatedAt: string;
}

export interface ExerciseDto {
  id: string;
  lessonId: string;
  type: ExerciseType;
  sortOrder: number;
  prompt: string;
  explanation: string | null;
  payloadJson: string;
  updatedAt: string;
}

export interface AdminLessonNode {
  id: string;
  unitId: string;
  title: string;
  description: string | null;
  status: ContentStatus;
  sortOrder: number;
  xpReward: number;
  vocabularyJson: string | null;
  updatedAt: string;
  exercises: ExerciseDto[];
}

export interface AdminUnitNode {
  id: string;
  courseId: string;
  title: string;
  description: string | null;
  status: ContentStatus;
  sortOrder: number;
  updatedAt: string;
  lessons: AdminLessonNode[];
}

export interface AdminCourseTree {
  id: string;
  slug: string;
  title: string;
  description: string | null;
  level: string;
  status: ContentStatus;
  sortOrder: number;
  coverImageUrl: string | null;
  updatedAt: string;
  units: AdminUnitNode[];
}

export interface MediaAsset {
  id: string;
  storageKey: string;
  url: string;
  contentType: string;
  sizeBytes: number;
  uploadedByUserId: string;
  createdAt: string;
}

export interface PresignMediaResponse {
  assetId: string;
  storageKey: string;
  uploadUrl: string;
  publicUrl: string;
  uploadMethod: string;
  expiresAtUtc: string;
  storageProvider: string;
}

export interface AnalyticsOverview {
  fromDate: string;
  toDate: string;
  totalUsers: number;
  newUsersInRange: number;
  dau: number;
  wau: number;
  mau: number;
  totalLessonsCompletedInRange: number;
  totalXpInRange: number;
  dailySeries: {
    date: string;
    activeUsers: number;
    newUsers: number;
    lessonsCompleted: number;
    xpEarned: number;
  }[];
  weeklyRetention: {
    cohortWeekStart: string;
    cohortSize: number;
    retainedWeek1Count: number;
    retainedWeek1Percent: number;
  }[];
}

export interface FeatureUseRow {
  feature: string;
  people: number;
  finishers: number;
  returning: number;
  opened: number;
  finished: number;
}

export interface HardLessonStat {
  lessonId: string;
  lessonTitle: string;
  unitTitle: string;
  totalAttempts: number;
  averageAccuracyPercent: number;
  failRatePercent: number;
}

export interface AdminAchievement {
  id: string;
  code: string;
  title: string;
  description: string;
  iconName: string;
  ruleType: number;
  threshold: number;
  isActive: boolean;
  unlockedUsersCount: number;
}

export interface AppSetting {
  key: string;
  valueJson: string;
  description: string | null;
  updatedAt: string;
}

export interface AuditLogItem {
  id: string;
  actorUserId: string;
  actorEmail: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  metadataJson: string | null;
  ipAddress: string | null;
  createdAt: string;
}

/** Việc đang chờ quản trị viên, máy chủ trả chung một lần. */
export interface AdminTodo {
  lessonsInReview: number;
  openReports: number;
  unusualXp: number;
  unmatchedPayments: number;
  failingServices: string[];
  featuresOff: string[];
  releasesWaiting: number;
}

export type Audience = "all" | "admins" | "people" | "percent";
export interface FeaturePerson { id: string; email: string; displayName: string }
export interface FeatureState {
  code: string;
  group: string;
  isOn: boolean;
  /** Người học có dùng được thật không, sau khi tính cả hẹn giờ và cấu hình máy chủ. */
  isEffective: boolean;
  why: string | null;
  missing: string[];
  perPerson: boolean;
  audience: Audience;
  people: FeaturePerson[];
  percent: number;
  onAtUtc: string | null;
  offAtUtc: string | null;
  /** Gửi lại khi lưu để máy chủ biết có ai đổi trước mình không. */
  revision: string;
  updatedAtUtc: string | null;
}
export interface FeatureList { items: FeatureState[]; serverTimeUtc: string }
export interface FeatureRule { on: boolean; audience: Audience; userIds: string[]; percent: number; onAt: string | null; offAt: string | null }
export interface FeatureHistoryItem { id: string; atUtc: string; actorEmail: string | null; before: FeatureRule; after: FeatureRule; reason: string; people: FeaturePerson[] }

export const PLATFORMS = ["android", "windows", "macos", "ios", "linux"] as const;
export type Platform = (typeof PLATFORMS)[number];
export interface ReleaseFile { name: string; url: string; size: number; sha256: string | null; downloads: number }
export type ReleaseState = "new" | "announced" | "scheduled" | "held" | "recalled";
export interface ReleaseRow {
  id: string; version: string; platform: Platform; state: ReleaseState; isCurrent: boolean; publishedAtUtc: string; announceAtUtc: string | null; reason: string | null;
  notesVi: string | null; notesEn: string | null; sourceNotes: string | null; files: ReleaseFile[]; pageUrl: string; updatedAtUtc: string;
}
export type Stage = "released" | "beta" | "paused" | "none";
export interface PlatformSupport {
  platform: Platform; minOs: string | null; testedOs: string | null; endsOn: string | null; noteVi: string | null; noteEn: string | null; isBeta: boolean;
  minimumVersion: string | null; nudge: "gentle" | "recommended" | "required"; nudgeVi: string | null; nudgeEn: string | null; updatedAtUtc: string | null;
}
export interface PlatformCard { platform: Platform; stage: Stage; currentVersion: string | null; currentPublishedAtUtc: string | null; files: ReleaseFile[]; support: PlatformSupport }
export interface StoreRow { id: string; name: string; platform: Platform; version: string | null; submittedOn: string | null; state: number; link: string | null; note: string | null; updatedAtUtc: string }
export interface ReleaseBoard {
  platforms: PlatformCard[]; releases: ReleaseRow[]; stores: StoreRow[]; settings: { autoAnnounce: boolean };
  sync: { lastSuccessUtc: string | null; lastTryUtc: string | null; failed: boolean }; serverTimeUtc: string;
}

export interface PlanReport {
  revenueThisMonth: { name: string; amountVnd: number; orders: number }[];
  aiDays: { day: string; turns: number; users: number; costUsd: number }[];
  aiUsers30Days: number;
  aiCost30DaysUsd: number;
  costPerUserUsd: number;
  sharedExplanations: number;
  reusedExplanations: number;
  aiFailing: boolean;
}

export interface FirstSteps { registeredUsers: number; completedFirstLesson: number; firstLessonRatePercent: number; reachedStreak7Days: number; streak7RatePercent: number }
