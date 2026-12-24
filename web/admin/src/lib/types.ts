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

export const EXERCISE_TYPE_LABELS: Record<ExerciseType, string> = {
  0: "Trắc nghiệm (Multiple Choice)",
  1: "Dịch Anh → Việt",
  2: "Dịch Việt → Anh",
  3: "Sắp xếp từ (Word Order)",
  4: "Điền vào chỗ trống (Fill Blank)",
  5: "Nghe & Gõ lại (Listen & Type)",
  6: "Nghe & Chọn (Listen & Choose)",
  7: "Ghép cặp (Match Pairs)",
  8: "Luyện nói (Speaking)",
  9: "Sửa câu sai (Error Correction)",
  10: "Dịch câu có gợi ý (Guided Translation)",
};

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
