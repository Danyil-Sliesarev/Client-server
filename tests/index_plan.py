"""Measure the availability query before and after the migration's index."""
import sqlite3
import statistics
import time

QUERY = """SELECT StartsAt, EndsAt FROM Reservations
WHERE ResourceId=? AND Status <> 'cancelled' AND StartsAt < ? AND EndsAt > ?
ORDER BY StartsAt"""
ARGS = (12, 144100, 144000)

def measure(db):
    plan = db.execute("EXPLAIN QUERY PLAN " + QUERY, ARGS).fetchall()
    result = db.execute(QUERY, ARGS).fetchall()
    samples = []
    for _ in range(9):
        start = time.perf_counter_ns()
        for _ in range(40):
            db.execute(QUERY, ARGS).fetchall()
        samples.append((time.perf_counter_ns()-start)/40_000)
    return plan, result, statistics.median(samples)

with sqlite3.connect(":memory:") as db:
    db.execute("""CREATE TABLE Reservations (
    ResourceId integer, StartsAt integer, EndsAt integer, Status text)""")
    db.execute("CREATE INDEX IX_Reservations_ResourceId ON Reservations(ResourceId)")
    db.executemany("INSERT INTO Reservations VALUES (?,?,?,?)", (
        (resource, slot*60, slot*60+45, "confirmed")
        for resource in range(1,21) for slot in range(5000)
    ))
    old = measure(db)
    db.execute("CREATE INDEX IX_Reservations_ResourceId_StartsAt ON Reservations(ResourceId, StartsAt)")
    new = measure(db)
    assert old[1] == new[1] and "ResourceId_StartsAt" in str(new[0])
    print("Same result:", old[1])
    print(f"Before: {old[0]} | {old[2]:.2f} µs")
    print(f"After:  {new[0]} | {new[2]:.2f} µs")
    print(f"Median ratio: {old[2]/new[2]:.2f}x")
