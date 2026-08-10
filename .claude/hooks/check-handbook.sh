#!/usr/bin/env bash
# 커밋 직전 핸드북 갱신 여부를 검사한다 (경고만, 차단하지 않음).
#
# src/** 변경이 스테이징됐는데 docs/handbook/** 변경이 없으면 경고 JSON을 출력한다.
# CLAUDE.md의 "문서 규칙" 절과 짝을 이룬다.
#
# 등록 위치: .claude/settings.json → hooks.PreToolUse (matcher: Bash, if: Bash(git commit*))
set -u

cd "${CLAUDE_PROJECT_DIR:-.}" 2>/dev/null || exit 0

staged_src=$(git diff --cached --name-only -- 'src/' 'tools/' 2>/dev/null)
staged_doc=$(git diff --cached --name-only -- 'docs/handbook/' 2>/dev/null)

if [ -n "$staged_src" ] && [ -z "$staged_doc" ]; then
  cat <<'JSON'
{"systemMessage":"핸드북 미갱신: 코드 변경이 스테이징됐지만 docs/handbook/** 변경이 없습니다.","hookSpecificOutput":{"hookEventName":"PreToolUse","additionalContext":"이 커밋에 src/** 또는 tools/** 변경이 포함돼 있으나 docs/handbook/** 갱신이 없다. CLAUDE.md의 문서 규칙상 코드 변경과 핸드북 갱신은 같은 커밋에 들어가야 한다. handbook 스킬을 사용해 가이드 또는 ADR을 작성하고 스테이징한 뒤 다시 커밋해라. 오타 수정·서식·순수 리팩터링처럼 문서가 불필요한 변경이라면, 그 이유를 사용자에게 한 줄로 밝히고 그대로 커밋을 진행해라."}}
JSON
fi

exit 0
