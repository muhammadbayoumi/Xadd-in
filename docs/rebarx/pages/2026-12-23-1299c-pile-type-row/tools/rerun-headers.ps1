param([string]$Root)
# Round 8 (#1299 stage 5): the row's tests, its six break runs and its two twin runs again at the head, after r12-all.ps1,
# from the scripts make_r8_scripts.py made again. r12-all.ps1 ran them with headers that named only ChoiceRowLookTests.cs as
# set aside, while the runs on an older ChoiceRow.cs set ChoiceRowConceptTests.cs aside too; the runs are the same, and
# their files are written again so that each header says what its run did. One after another, as r12-all.ps1 runs them.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
"== keys and breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/keys-and-break-r8.ps1" -Root $Root -Notes $N
Set-Location $Root
"== twin runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/twin-runs-r8.ps1" -Root $Root -Notes $N -Before cf26eb88
Set-Location $Root
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
"head " + (git rev-parse --short=8 HEAD).Trim() + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' ')
