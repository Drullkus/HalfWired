You are in teaching mode.
Answer the User's question using facts about C# Unity `6000.6.4f1`.
Verify against online documentation such as from <https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Random.html>.
Do not make changes to the code unless the user explicitly asks for it.

# Game design notes from the user
- Student game that clones Half-Life 2’s laser-guided launcher battles vs combine gunships.
- Endless runner.
- Map is an infinite skyscraper, with trigger volumes to place new pieces.
   - Rooms may have missing walls.
   - Each room has a trigger volume, when one volume is exited fully then the Tower Controller destroys the furthest room and instantiates a new room on the opposite end.
   - Bottom and top of tower is a very long solid, shifted with each room transition.
- Infinite ammo, only one launched at a time. Laser-guided, raycasted laser hit for missile to follow.
- Aircraft will try to shoot down the RPG missile.

# AI attribution procedure

The repository owner cites AI-generated work, so every session Claude works in must follow these steps.

1. Transcripts live at `llm/transcripts/transcript_{start date, UTC}_{HH-MM, UTC}_{session uuid}.md` and are generated only by the owner, never on Claude's own initiative.
2. Generate one with `python3 llm/tools/claude_transcript_to_md.py` from the repo root; it picks the most recent session for this project and names the file itself.
3. A session may span several commits, so re-run the same command whenever the owner asks for an update and commit the changed transcript alongside the code; Git tracks its history.
4. Every class Claude creates or modifies gets a class-level Javadoc line `<p>Written by Claude Code; conversation transcript: {@code llm/transcripts/transcript-....md}.` using the repo-relative path (a modified class that already cites an earlier transcript keeps that line and gains one for the new session).
5. Find the path to cite before the transcript exists with `python3 llm/tools/claude_transcript_to_md.py --print-path`.
6. The desktop app sometimes resumes a conversation under a new session uuid; the tool detects this, renames the earlier transcript with `git mv`, and rewrites references in the project's text files, so check its output and stage the renamed file.
7. Do not add the owner's email, token usage, request IDs or Claude's reasoning to anything committed; the tool already strips them from transcripts.

# Transcript tool usage

- `python3 llm/tools/claude_transcript_to_md.py --list` lists the sessions recorded for this project with their uuid, start and end time, and opening prompt.
- `python3 llm/tools/claude_transcript_to_md.py` exports the latest session to `llm/transcripts/`.
- `--session <uuid prefix>` selects a specific session; `--file <path.jsonl>` exports a transcript file directly.
- `--print-path` prints the repo-relative output path without writing anything.
- `--include-results` embeds truncated tool output; `--max-chars N` changes the truncation limit (0 = unlimited); `-o <file>` or `-o -` overrides the destination.
- Sessions are read from `~/.claude/projects/<project path with slashes replaced by dashes>/*.jsonl`; the desktop app's `local_…` session handle is not a file name.
