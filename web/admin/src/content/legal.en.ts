import type { LegalDocs } from "./legal.vi";

/** Bản dịch của `legal.vi.ts`. Bản tiếng Việt là bản chính: dịch đủ ý, không thêm bớt cam kết. */
export const legalEn: LegalDocs = {
  privacy: {
    title: "VinaFlash privacy policy",
    updated: "2026-12-30",
    body: `
VinaFlash is an app for learning English.

## 1. Data we collect
- **Account:** email, display name, username, password (stored only as a hash), and year of birth if you provide it. If you sign in with Google, we also store your Google account ID, and take your email and name from Google. We never receive your Google password, contacts or mail.
- **Learning:** lessons completed, wrong answers, review cards, XP, streaks, goals and time zone.
- **What you write while learning:** what you teach Nghé, the story you are reading, upcoming real events (name, date and lines you write yourself), things you have managed to do in English, and words you save from quick lookup. Please do not write other people's private information here.
- **Feature use counts (only if you turn on analytics consent):** how many times a day you open and finish each new learning feature. What you study is not included.
- **In the app:** coins, gems, items, avatar, events and leagues.
- **Social (if you use it):** friends, follows, gifts, reactions and reports of violations.
- **Device and notifications:** push notification token, device name, notification preferences and history.
- **Technical:** IP address in server logs and security logs.
- **Energy and plans:** energy used and added, and your current plan (type, start date, end date).
- **Buying gems or a plan (if you do):** the package chosen, amount, order code, time, transaction code and transfer note as reported by the bank. We do not receive your bank password or card number.
- **AI (if it is turned on and you agree):** what you write or say, converted to text; short things Bông remembers about you (you can view, delete or turn this off in the app); wrong answers you ask about; and the AI's replies. An explanation of an exercise is stored and shared with other learners, without any information about who asked. When you tap **Báo câu này** (report this message), we store the AI message, what you had just said to it, the reason and your account ID so we can review it; reports are deleted when you delete your account.

If you are not signed in, your progress stays only on your device.

## 2. Microphone and voice
The microphone is used only for speaking exercises, talking to the AI and voice calls with characters, and only when you allow it. Speech recognition is done by the service built into your device (usually Google's on Android; Apple's on iPhone, iPad and Mac; both may send audio to their own systems). On Windows, starting with version 1.7.0, recognition runs inside the app on your computer: the audio is not sent anywhere and is not saved. VinaFlash's servers do not receive recordings; the server may receive the recognised text in order to score it.

**Voice box** (if you use it) keeps a few recordings of your voice on your device so you can listen back. They are not uploaded, not synced to other devices and not included in Android's automatic backup. You can delete each one in the app, and removing the app deletes them all. They leave the device only when you choose to save them elsewhere yourself.

## 2a. Quick lookup from other apps
On Android, the app receives only the text you select and send to VinaFlash. On Windows, the app reads the clipboard only at the moment you press the shortcut. Lookup happens on your device. Only words you choose to save are kept.

## 3. What we use it for
To let you sign in, sync progress between devices, work out rewards and rankings, send the notifications you choose, prevent cheating and fix errors.

We do not sell data, show ads or track you across other apps.

## 4. What other people can see
Your name, avatar and achievements may be visible to other users depending on the profile setting you choose. Your email is not shown. Accounts registered as under 16 are set to Private, with social features turned off. AI features are only open to accounts with a birth year showing the person is 18 or older.

## 5. Service providers that process data for us
- Render (server), Neon (database), Vercel (this website), Cloudflare R2 (lesson images and audio).
- Cloudinary: lesson illustrations.
- Brevo: sends password reset codes, payment receipts and the feedback you submit on this website.
- SePay and the receiving bank: tell us that a transfer has arrived. VietQR: the list of banks and opening the banking app you choose.
- Sentry: technical error reports (error type, version, function name). Emails, sign-in tokens, learning content and payment details are filtered out.
- Cloudflare Turnstile: tells people from bots on pages with a form.
- Cloudflare Web Analytics: counts website visits without cookies.
- Google (sign-in): confirms that you own the Google account when you choose to sign in with Google in the app. Google knows that you signed in to VinaFlash, not what you study.
- Google Firebase Cloud Messaging: delivers push notifications to phones.
- Google (Gemini API): receives what you write or say, as text, to write the reply, together with your level, current lesson, a few words you are about to forget, common mistakes and what Bông remembers about you. Only when the feature is turned on, you have entered a birth year showing you are 18 or older, and you agree. Your name, email, account ID and audio are not sent. We use the free plan: Google may use this content to improve its products and people may read it, so please do not share private matters.

These providers' servers may be located outside Vietnam.

## 6. How long we keep data, and deletion
- Notifications: 60 days. Activity feed: 90 days. Password reset codes: valid for 15 minutes, deleted after about 1 day.
- Payment orders: kept for reconciliation and complaints. When an account is deleted, its orders are no longer linked to you and the transfer notes are deleted.
- Account data: kept until you ask us to delete it.
- Deletion requests: we wait 14 days in case you change your mind, then delete your email, name, password, devices, notifications, friends and anything you wrote. The record of coin transactions, points and lesson history is kept in a form no longer linked to you.

[Request account deletion here](/delete-account).

## 7. Your rights
In the app, open **Settings**, then **Privacy**, to read this policy, give or withdraw consent (microphone, AI Tutor, analytics), export a copy of your data and request account deletion. You can also change your password and sign out of all devices.

## 8. Security
Data is sent over HTTPS. Passwords and verification codes are stored only as hashes. No system is completely secure.

## 9. Contact
{contact}

When this policy changes, the date at the top of the page changes too.
`,
  },
  terms: {
    title: "Terms of use",
    updated: "2026-12-27",
    body: `
## 1. The service
VinaFlash is an English-learning app developed by an individual in Vietnam. By using the app, you agree to the terms below.

## 2. Your account
Keep your password private; you are responsible for activity in your account. People under 16 need permission from a parent or guardian before paying for anything.

## 3. Coins and gems
Coins and gems can only be used in VinaFlash. They cannot be exchanged for money or moved to another account, except through the app's gift feature. Gems are added after the bank reports that the full amount has arrived. A wrong amount or transfer note may delay this. See the [refund policy](/refund).

## 4. Energy, Pro and Max
Starting a new lesson uses some energy. It refills every day, and reviewing costs no energy. The amounts used and earned may be adjusted; the current numbers are always shown in the app.

Pro and Max plans (when sold) are bought for a set period and paid once by bank transfer. They do not renew automatically and nothing is charged automatically. If you buy more while a plan is active, the time is added on. If you upgrade from Pro to Max, the remaining Pro time is converted into Max days at the rate shown before you pay. When a plan ends, your account returns to the free version and keeps its progress. Plan benefits belong to one account and cannot be transferred.

## 5. AI features
AI chat, voice calls and explanations are generated by an outside service, so they can be wrong. Do not rely on them where accuracy matters, and do not enter private information. There is a daily limit, shown in the app. These features may be paused when the service has problems. They are not for people under 18, as Google requires.

## 6. Conduct
Do not cheat for points, harass others, disrupt the app or use offensive names. Accounts that break these rules may be restricted or locked, and you can appeal in the app.

## 7. Limits
Lesson content is for reference and does not replace a certificate or a class. The app may be paused for maintenance. We try to keep your data safe but do not guarantee that the service will run without interruption.

## 8. Changes and contact
When these terms change, the date at the top of the page changes too. These terms are governed by the laws of Vietnam.

{contact}
`,
  },
  refund: {
    title: "Refund policy",
    updated: "2026-12-27",
    body: `
## When you can get a refund
- You paid but the gems were not added, and we cannot add them for you.
- You paid by mistake, paid twice, or paid too little and do not want to pay the rest.
- You changed your mind within 7 days of paying and have not used the gems from that order.

**Pro and Max plans:** if you change your mind within the first 7 days, we refund the unused time, counted in days. If you cannot use Max because the AI is down for a long time, the remaining time is refunded too. The plan stops as soon as it is refunded; your learning progress is not lost. Plans do not renew automatically, so nothing further is charged.

Gems you have already used cannot be refunded. Gems from a refunded order are taken back.

## How to ask
1. In the app, open the **Shop**, choose **Buy gems**, then **Purchase history**, and copy the order code (it starts with VF).
2. Send the order code, the amount and the time of the transfer to the address below, from your account's email.
3. We reply within 3 working days and send the money back to the same bank account it came from.

We never ask for passwords, one-time codes or photos of bank cards.

## Contact
{contact}
`,
  },
};
