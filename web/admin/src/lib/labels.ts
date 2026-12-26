/** Đổi mã nội bộ của máy chủ sang chữ cho người quản trị đọc. Không hiện mã hay số enum trên giao diện. */

const AUDIT_ACTIONS: Record<string, string> = {
  USER_LOCK: "Khóa tài khoản",
  USER_UNLOCK: "Mở khóa tài khoản",
  USER_ROLE_CHANGE: "Đổi quyền",
  USER_REVOKE_TOKENS: "Đăng xuất mọi thiết bị",
  SUPPORT_STREAK_RESTORE: "Khôi phục chuỗi ngày học",
  ECONOMY_MANUAL_ADJUST: "Điều chỉnh xu, kim cương",
  PAYMENT_ORDER_APPROVE: "Duyệt tay đơn nạp",
  PAYMENT_ORDER_REFUND: "Ghi nhận hoàn tiền",
  PAYMENT_EVENT_ATTACH: "Gắn giao dịch vào đơn",
  PAYMENT_EVENT_RESOLVE: "Đánh dấu giao dịch đã xử lý",
  PAYMENT_RECONCILE: "Đối soát tiền nạp",
  PAYMENT_EXPORT: "Xuất danh sách đơn nạp",
  TOPUP_PACKAGE_CREATE: "Thêm gói nạp",
  TOPUP_PACKAGE_UPDATE: "Sửa gói nạp",
  ENERGY_RULES_UPDATE: "Sửa luật năng lượng",
  PLAN_RULES_UPDATE: "Sửa cấu hình gói",
  PLAN_GRANT: "Tặng gói",
  PLAN_REVOKE: "Thu hồi gói",
  ENERGY_GRANT: "Chỉnh năng lượng",
  SHOP_ITEM_CREATE: "Thêm vật phẩm",
  SHOP_ITEM_UPDATE: "Sửa vật phẩm",
  SETTING_UPDATE: "Đổi cấu hình",
  SEASONAL_EVENT_CREATE: "Tạo sự kiện",
  SEASONAL_EVENT_UPDATE: "Sửa sự kiện",
  SEASONAL_EVENT_EMERGENCY_ENABLE: "Bật lại sự kiện",
  SEASONAL_EVENT_EMERGENCY_DISABLE: "Tắt khẩn sự kiện",
  MODERATION_SANITIZE_NAME: "Đổi tên vi phạm",
  MODERATION_REPORT_RESOLVE: "Xử lý báo cáo",
  MODERATION_FEED_HIDE: "Ẩn bài trên bảng tin",
  MEDIA_PRESIGN: "Tải tệp lên",
  MEDIA_DELETE: "Xóa tệp",
  LEAGUE_WEEK_SETTLE: "Chốt tuần giải đấu",
  LEAGUE_ANOMALY_DISQUALIFY: "Loại khỏi giải đấu",
  LEAGUE_ANOMALY_DISMISS: "Xác nhận XP hợp lệ",
  COURSE_CREATE: "Tạo khóa học",
  COURSE_UPDATE: "Sửa khóa học",
  COURSE_DELETE: "Xóa khóa học",
  COURSE_IMPORT: "Nhập khóa học",
  UNIT_CREATE: "Tạo chương",
  UNIT_UPDATE: "Sửa chương",
  UNIT_DELETE: "Xóa chương",
  LESSON_CREATE: "Tạo bài học",
  LESSON_UPDATE: "Sửa bài học",
  LESSON_DELETE: "Xóa bài học",
  LESSON_DUPLICATE: "Nhân bản bài học",
  EXERCISE_CREATE: "Tạo bài tập",
  EXERCISE_UPDATE: "Sửa bài tập",
  EXERCISE_DELETE: "Xóa bài tập",
  CONTENT_SUBMIT_REVIEW: "Gửi duyệt nội dung",
  CONTENT_APPROVE_PUBLISH: "Duyệt và xuất bản",
  CONTENT_REORDER: "Sắp xếp lại nội dung",
  CAMPAIGN_CREATE: "Tạo chiến dịch",
  CAMPAIGN_SEND: "Gửi chiến dịch",
  AI_TUTOR_EMERGENCY_TOGGLE: "Bật/tắt khẩn AI Gia sư",
  ACHIEVEMENT_CREATE: "Tạo thành tích",
  ACHIEVEMENT_UPDATE: "Sửa thành tích",
  ACHIEVEMENT_DELETE: "Xóa thành tích",
};

const ENTITIES: Record<string, string> = {
  AppUser: "Tài khoản",
  User: "Tài khoản",
  UserProfileStats: "Hồ sơ học tập",
  Course: "Khóa học",
  Unit: "Chương",
  Lesson: "Bài học",
  Exercise: "Bài tập",
  Achievement: "Thành tích",
  ShopItem: "Vật phẩm",
  SeasonalEvent: "Sự kiện",
  NotificationCampaign: "Chiến dịch",
  MediaAsset: "Tệp",
  UserReport: "Báo cáo",
  LeagueSeason: "Mùa giải",
  AppSetting: "Cấu hình",
  ActivityEvent: "Bài trên bảng tin",
};

const CAMPAIGN_STATUS: Record<string, string> = {
  Draft: "Bản nháp",
  Scheduled: "Đã hẹn giờ",
  Sending: "Đang gửi",
  Sent: "Đã gửi",
  Cancelled: "Đã hủy",
};

const CONTENT_STATUS: Record<string, string> = {
  Draft: "Bản nháp",
  InReview: "Chờ duyệt",
  Published: "Đã xuất bản",
  Archived: "Đã lưu trữ",
};

/** Dòng thời gian trộn mã nhật ký với câu tiếng Việt: câu đã đọc được thì giữ nguyên. */
export const auditAction = (code: string) => AUDIT_ACTIONS[code] ?? code;
export const auditActionLabel = (code: string) => AUDIT_ACTIONS[code] ?? "Thao tác khác";
export const entityLabel = (name: string) => ENTITIES[name] ?? "Mục khác";
export const campaignStatusLabel = (status: string) => CAMPAIGN_STATUS[status] ?? "Không rõ";
export const contentStatusLabel = (status: string) => CONTENT_STATUS[status] ?? "Không rõ";

/** Tên các trường trong chi tiết nhật ký. Trường không có tên ở đây (mã định danh, khóa kỹ thuật) không hiện. */
const DETAIL_FIELDS: Record<string, string> = {
  title: "Tiêu đề",
  name: "Tên",
  email: "Email",
  reason: "Lý do",
  note: "Ghi chú",
  oldname: "Tên cũ",
  newname: "Tên mới",
  oldstreak: "Chuỗi cũ",
  restoredstreak: "Chuỗi sau khôi phục",
  previousroles: "Quyền cũ",
  newrole: "Quyền mới",
  revokedcount: "Số phiên đã đăng xuất",
  revokedtokens: "Số phiên đã đăng xuất",
  audiencesegment: "Nhóm nhận",
  targetcount: "Số người nhận",
  status: "Trạng thái",
  isactive: "Đang bật",
  lockreporteduser: "Khóa người bị báo cáo",
  price: "Giá",
  units: "Số chương",
  lessons: "Số bài học",
  count: "Số mục",
  sizebytes: "Dung lượng",
  storagekey: "Tệp",
  valuejson: "Giá trị mới",
};

const SEGMENTS: Record<string, string> = {
  All: "Tất cả",
  StreakAtRisk: "Sắp mất chuỗi",
  Active7Days: "Có học trong 7 ngày",
  Inactive3Days: "Nghỉ từ 3 ngày",
};

const ROLES: Record<string, string> = { Admin: "Quản trị", Editor: "Biên tập", Moderator: "Kiểm duyệt", Support: "Hỗ trợ", User: "Người học" };

function detailValue(field: string, value: unknown): string | null {
  if (value === null || value === undefined || value === "") return null;
  if (typeof value === "boolean") return value ? "Có" : "Không";
  if (Array.isArray(value)) return value.map((v) => ROLES[String(v)] ?? String(v)).join(", ") || "Không có";
  const text = String(value);
  switch (field) {
    case "newrole":
      return ROLES[text] ?? text;
    case "audiencesegment":
      return SEGMENTS[text] ?? "Nhóm khác";
    case "status":
      // Trạng thái dạng số không có nghĩa với người đọc: bỏ qua
      return CONTENT_STATUS[text] ?? CAMPAIGN_STATUS[text] ?? null;
    case "sizebytes":
      return `${Math.max(1, Math.round(Number(value) / 1024))} KB`;
    case "storagekey":
      return text.split("/").pop() ?? null;
    case "valuejson":
      return text === "true" ? "Bật" : text === "false" ? "Tắt" : "Đã thay đổi";
    default:
      return typeof value === "object" ? null : text;
  }
}

/** Đổi dữ liệu đi kèm một dòng nhật ký thành các cặp "Tên: giá trị" đọc được. */
export function auditDetails(json?: string | null): { label: string; value: string }[] {
  if (!json) return [];
  let data: unknown;
  try {
    data = JSON.parse(json);
  } catch {
    return [];
  }
  if (typeof data !== "object" || data === null) return [];
  return Object.entries(data).flatMap(([key, raw]) => {
    const field = key.toLowerCase();
    const label = DETAIL_FIELDS[field];
    const value = label ? detailValue(field, raw) : null;
    return label && value !== null ? [{ label, value }] : [];
  });
}
