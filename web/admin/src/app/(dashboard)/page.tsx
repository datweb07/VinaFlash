"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { apiFetch } from "@/lib/api-client";
import type { AnalyticsOverview, HardLessonStat } from "@/lib/types";
import {
  Badge,
  EmptyState,
  ErrorBanner,
  Select,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

function toIsoDate(d: Date) {
  return d.toISOString().slice(0, 10);
}

export default function DashboardPage() {
  const [days, setDays] = React.useState<number>(14);

  const { from, to } = React.useMemo(() => {
    const end = new Date();
    const start = new Date();
    start.setDate(end.getDate() - (days - 1));
    return { from: toIsoDate(start), to: toIsoDate(end) };
  }, [days]);

  const overviewQuery = useQuery({
    queryKey: ["analytics-overview", from, to],
    queryFn: () =>
      apiFetch<AnalyticsOverview>(`/api/admin/analytics/overview?from=${from}&to=${to}`),
  });

  const hardLessonsQuery = useQuery({
    queryKey: ["analytics-hard-lessons"],
    queryFn: () => apiFetch<HardLessonStat[]>("/api/admin/analytics/hard-lessons"),
  });

  const data = overviewQuery.data;

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Tổng quan hệ thống</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Theo dõi tăng trưởng người học, hoạt động hằng ngày và tỷ lệ giữ chân.
          </p>
        </div>

        <div className="w-44">
          <Select
            aria-label="Khoảng thời gian"
            value={String(days)}
            onChange={(e) => setDays(Number(e.target.value))}
          >
            <option value="7">7 ngày gần nhất</option>
            <option value="14">14 ngày gần nhất</option>
            <option value="30">30 ngày gần nhất</option>
          </Select>
        </div>
      </div>

      {overviewQuery.isError && (
        <ErrorBanner message={(overviewQuery.error as Error).message} />
      )}

      {/* KPI Row */}
      {overviewQuery.isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {[1, 2, 3, 4].map((i) => (
            <Skeleton key={i} className="h-28" />
          ))}
        </div>
      ) : data ? (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <SurfaceCard>
              <p className="text-xs font-medium text-[var(--text-secondary)]">Tổng người dùng</p>
              <p className="mt-2 text-3xl font-bold">{data.totalUsers}</p>
              <p className="mt-1 text-xs text-[var(--semantic-success)]">
                +{data.newUsersInRange} mới trong {days} ngày
              </p>
            </SurfaceCard>

            <SurfaceCard>
              <p className="text-xs font-medium text-[var(--text-secondary)]">DAU / WAU / MAU</p>
              <p className="mt-2 text-3xl font-bold text-[var(--accent-primary)]">{data.dau}</p>
              <p className="mt-1 text-xs text-[var(--text-secondary)]">
                WAU: {data.wau} • MAU: {data.mau}
              </p>
            </SurfaceCard>

            <SurfaceCard>
              <p className="text-xs font-medium text-[var(--text-secondary)]">Bài học hoàn thành</p>
              <p className="mt-2 text-3xl font-bold">{data.totalLessonsCompletedInRange}</p>
              <p className="mt-1 text-xs text-[var(--text-secondary)]">Trong {days} ngày qua</p>
            </SurfaceCard>

            <SurfaceCard>
              <p className="text-xs font-medium text-[var(--text-secondary)]">Tổng XP đạt được</p>
              <p className="mt-2 text-3xl font-bold text-[var(--semantic-warning-text)]">
                {data.totalXpInRange}
              </p>
              <p className="mt-1 text-xs text-[var(--text-secondary)]">Trong {days} ngày qua</p>
            </SurfaceCard>
          </div>

          {/* Charts */}
          <div className="grid gap-6 lg:grid-cols-2">
            <SurfaceCard>
              <h2 className="mb-4 text-sm font-semibold">Người học hoạt động &amp; Đăng ký mới</h2>
              <div className="h-64 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={data.dailySeries}>
                    <CartesianGrid strokeDasharray="3 3" stroke="var(--border-subtle)" />
                    <XAxis dataKey="date" tick={{ fontSize: 11 }} stroke="var(--text-secondary)" />
                    <YAxis tick={{ fontSize: 11 }} stroke="var(--text-secondary)" />
                    <Tooltip />
                    <Line
                      type="monotone"
                      dataKey="activeUsers"
                      name="Hoạt động (DAU)"
                      stroke="var(--accent-primary)"
                      strokeWidth={2}
                      dot={false}
                    />
                    <Line
                      type="monotone"
                      dataKey="newUsers"
                      name="Người dùng mới"
                      stroke="var(--semantic-success)"
                      strokeWidth={2}
                      dot={false}
                    />
                  </LineChart>
                </ResponsiveContainer>
              </div>
            </SurfaceCard>

            <SurfaceCard>
              <h2 className="mb-4 text-sm font-semibold">XP &amp; Bài học hoàn thành theo ngày</h2>
              <div className="h-64 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={data.dailySeries}>
                    <CartesianGrid strokeDasharray="3 3" stroke="var(--border-subtle)" />
                    <XAxis dataKey="date" tick={{ fontSize: 11 }} stroke="var(--text-secondary)" />
                    <YAxis tick={{ fontSize: 11 }} stroke="var(--text-secondary)" />
                    <Tooltip />
                    <Bar dataKey="xpEarned" name="XP" fill="var(--accent-primary)" radius={[4, 4, 0, 0]} />
                    <Bar
                      dataKey="lessonsCompleted"
                      name="Bài xong"
                      fill="var(--semantic-success)"
                      radius={[4, 4, 0, 0]}
                    />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </SurfaceCard>
          </div>

          {/* Retention & Hard Lessons */}
          <div className="grid gap-6 lg:grid-cols-2">
            <SurfaceCard>
              <h2 className="mb-3 text-sm font-semibold">Tỷ lệ giữ chân theo tuần (Week-1 Retention)</h2>
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-[var(--border-subtle)] text-xs text-[var(--text-secondary)]">
                      <th className="py-2">Tuần đăng ký</th>
                      <th className="py-2">Cohort</th>
                      <th className="py-2">Quay lại tuần sau</th>
                      <th className="py-2 text-right">Tỷ lệ</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.weeklyRetention.map((row) => (
                      <tr key={row.cohortWeekStart} className="border-b border-[var(--border-subtle)]/60">
                        <td className="py-2.5 font-medium">{row.cohortWeekStart}</td>
                        <td className="py-2.5">{row.cohortSize}</td>
                        <td className="py-2.5">{row.retainedWeek1Count}</td>
                        <td className="py-2.5 text-right">
                          <Badge tone={row.retainedWeek1Percent >= 30 ? "success" : "neutral"}>
                            {row.retainedWeek1Percent}%
                          </Badge>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </SurfaceCard>

            <SurfaceCard>
              <h2 className="mb-3 text-sm font-semibold">Bài học có tỷ lệ sai cao</h2>
              {hardLessonsQuery.isLoading ? (
                <Skeleton className="h-40" />
              ) : !hardLessonsQuery.data?.length ? (
                <EmptyState
                  title="Chưa có dữ liệu làm bài"
                  description="Thống kê bài học khó sẽ xuất hiện khi người học hoàn thành bài tập."
                />
              ) : (
                <div className="space-y-2.5">
                  {hardLessonsQuery.data.slice(0, 6).map((item) => (
                    <div
                      key={item.lessonId}
                      className="flex items-center justify-between rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-canvas)] px-3 py-2"
                    >
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium">{item.lessonTitle}</p>
                        <p className="truncate text-xs text-[var(--text-secondary)]">
                          {item.unitTitle} • {item.totalAttempts} lượt làm
                        </p>
                      </div>
                      <Badge tone={item.averageAccuracyPercent < 60 ? "error" : "warning"}>
                        {item.averageAccuracyPercent}% đúng
                      </Badge>
                    </div>
                  ))}
                </div>
              )}
            </SurfaceCard>
          </div>
        </>
      ) : null}
    </div>
  );
}
