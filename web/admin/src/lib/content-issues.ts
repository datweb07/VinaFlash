/**
 * Lời soát câu hỏi do ContentChecker ở máy chủ viết sẵn tiếng Việt và dùng chung với app, nên không đổi được.
 * Bảng này nhận ra từng lời để trang tiếng Anh có bản dịch. Lời lạ thì hiện nguyên văn.
 */
const RULES: [RegExp, string][] = [
  [/^(?:Lời yêu cầu|Giải thích|Nội dung) thừa dấu cách hoặc dấu câu: "(.*)"\.$/s, "spacing"],
  [/^Gợi ý trùng với đáp án\.$/, "hintIsAnswer"],
  [/^Gợi ý chứa luôn đáp án\.$/, "hintIsAnswer"],
  [/^Gõ đúng câu loa đọc mà không được tính đúng\.$/, "listenNotAccepted"],
  [/^Phần sai "(.*)" không có trong câu\.$/, "wrongPartMissing"],
  [/^Chép lại câu sai vẫn được tính đúng\.$/, "wrongAccepted"],
  [/^Từ gợi ý "(.*)" không dùng tới trong đáp án\.$/, "hintUnused"],
  [/^Câu có \d+ chỗ trống nhưng đáp án "(.*)" không đủ từ/, "blanksShort"],
  [/^Đáp án không nằm trong các lựa chọn\.$/, "answerNotInChoices"],
  [/^Đáp án "(.*)" không nằm trong các lựa chọn\.$/, "wordNotInChoices"],
  [/^Có hơn một lựa chọn cùng đúng\.$/, "manyRight"],
  [/^"(.*)" nằm giữa câu nên không viết hoa\.$/, "noCapital"],
  [/^"(.*)" là tên riêng nên phải viết hoa\.$/, "needsCapital"],
  [/^Từ đầu câu phải viết hoa\.$/, "firstCapital"],
  [/^Từ nhiễu "(.*)" trùng với một từ trong câu\.$/, "extraInSentence"],
  [/^Từ nhiễu "(.*)" không viết hoa\.$/, "noCapital"],
  [/^Thứ tự thay thế không dùng đúng các từ của câu\.$/, "otherOrder"],
  [/^Các lựa chọn viết hoa không thống nhất\.$/, "mixedCapitals"],
  [/^Lựa chọn có câu có dấu chấm, có câu không\.$/, "mixedStops"],
  [/^Lời yêu cầu chứa luôn đáp án\.$/, "promptHasAnswer"],
  [/^Câu mẫu trong giải thích khác đáp án\.$/, "modelDiffers"],
  [/^(?:Lựa chọn|Đáp án|Cột trái|Cột phải) trùng nhau: "(.*)"\.$/s, "repeated"],
];

export function readIssue(text: string): { key: string; word: string } | null {
  for (const [pattern, key] of RULES) {
    const match = pattern.exec(text);
    if (match) return { key, word: match[1] ?? "" };
  }
  return null;
}
