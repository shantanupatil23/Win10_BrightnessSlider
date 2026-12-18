---
name: plan-todos
description: >-
  Review, clarify, and triage raw items from todo.txt into project planning
  docs. Activate when the user runs /plan-todos or asks to triage/plan
  todo.txt.
---

# Plan & Triage Todos (`/plan-todos`)

Follow the `todo.txt` workflow in `AGENTS.md`:

1. **Review `todo.txt`:** Read all raw items in `todo.txt` (treat them as rough brainstormed ideas; never delete `todo.txt`).
2. **Clarify First:** Ask concise clarifying questions to resolve ambiguity, scope, and priority before finalizing a plan or writing code.
3. **Triage & Deepen:**
   - For simple, unambiguous items: propose adding them directly to the project's planning docs.
   - For heavy or ambiguous items: use `/grill-me` to lock down design choices and `/plan` to build an implementation plan.
4. **Verbatim Diff & Confirm:** Always show the raw `todo.txt` lines verbatim alongside the exact proposed planning-doc additions and get explicit confirmation before modifying or clearing any `todo.txt` item.
