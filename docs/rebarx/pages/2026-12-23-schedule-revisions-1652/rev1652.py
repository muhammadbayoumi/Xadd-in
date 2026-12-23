"""The Rev column's rule, by BS 8666:2020 5.3 and IStructE's Standard Method (3rd ed., chapter 2, EDI): a line whose cells changed, or
a new one, takes the issue's Rev; one that did not change keeps the Rev it had. A first issue marks nothing."""
CELLS=("Member","Bar mark","Type and size","No. of members","No. in each","Total no.","Length","Shape code","A","B")
def marks(issues):
    """issues: [(rev, rows)], oldest first; gives each issue's {bar mark: Rev}, "" for a line of the first issue."""
    out=[]; before={}; had={}
    for i,(rev,rows) in enumerate(issues):
        now={r["Bar mark"]:tuple(r[c] for c in CELLS) for r in rows}
        had={m:("" if i==0 else had[m] if before.get(m)==v else rev) for m,v in now.items()}
        out.append(had); before=now
    return out
