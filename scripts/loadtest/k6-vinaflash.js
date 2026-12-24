/**
 * VinaFlash Load Test Script (k6) — Giai đoạn 18
 * Kiểm thử 3 luồng chịu tải chính: Feed, Leaderboard, và Submit Lesson Attempt.
 *
 * Cách chạy:
 *   k6 run -e BASE_URL=http://localhost:5000 -e ACCESS_TOKEN=<jwt> -e LESSON_ID=<guid> scripts/loadtest/k6-vinaflash.js
 */
import http from "k6/http";
import { check, sleep } from "k6";

export const options = {
  stages: [
    { duration: "20s", target: 20 },
    { duration: "40s", target: 50 },
    { duration: "20s", target: 0 },
  ],
  thresholds: {
    http_req_failed: ["rate<0.01"],
    http_req_duration: ["p(95)<300"],
  },
};

const BASE_URL = __ENV.BASE_URL || "http://localhost:5000";
const ACCESS_TOKEN = __ENV.ACCESS_TOKEN || "";
const LESSON_ID = __ENV.LESSON_ID || "";

function authHeaders() {
  return {
    headers: {
      Authorization: `Bearer ${ACCESS_TOKEN}`,
      "Content-Type": "application/json",
    },
  };
}

export default function () {
  // 1. Health readiness check
  const healthRes = http.get(`${BASE_URL}/health/ready`);
  check(healthRes, { "health ready 200": (r) => r.status === 200 });

  if (!ACCESS_TOKEN) {
    sleep(1);
    return;
  }

  // 2. Feed fan-out on read (phân trang con trỏ)
  const feedRes = http.get(`${BASE_URL}/api/feed?limit=20`, authHeaders());
  check(feedRes, { "feed 200": (r) => r.status === 200 });

  // 3. Leaderboard (AllTime)
  const lbRes = http.get(`${BASE_URL}/api/leaderboards?scope=AllTime&limit=30`, authHeaders());
  check(lbRes, { "leaderboard 200": (r) => r.status === 200 });

  // 4. Submit lesson attempt (idempotent)
  if (LESSON_ID) {
    const attemptPayload = JSON.stringify({
      attemptId: crypto.randomUUID(),
      lessonId: LESSON_ID,
      totalQuestions: 5,
      correctCount: 5,
      wrongCount: 0,
      durationSeconds: 42,
    });
    const attemptRes = http.post(
      `${BASE_URL}/api/progress/attempts`,
      attemptPayload,
      authHeaders()
    );
    check(attemptRes, { "submit attempt 200": (r) => r.status === 200 });
  }

  sleep(0.5);
}
