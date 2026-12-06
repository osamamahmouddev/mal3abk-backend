"""Writes SQL that clones the first searchable venue (with its pitches, hours, prices, rules and policy) N times,
spread over Cairo areas and coordinates, for load testing. Never run it against production.

Usage: python3 tests/load/clone_venues.py <columns-file> <count> > clone.sql
The columns file has one line per table, "table|col1,col2,..." (see docs/architecture/load-test-2026-12.md)."""
import sys
cols_file, N = sys.argv[1], int(sys.argv[2])
cols={l.split('|')[0]: l.strip().split('|')[1].split(',') for l in open(cols_file)}
areas=["Nasr City","Maadi","Heliopolis","New Cairo","Helwan","Shubra","Zamalek","Mohandessin","Dokki","Haram","6th of October","Sheikh Zayed","Mokattam","Ain Shams","Obour"]
Q='"'
def sel(table, overrides):
    return ", ".join(overrides.get(c.strip(Q), "s."+c) for c in cols[table])
def ins(table, select_sql):
    return "INSERT INTO venues.%s (%s) %s;" % (table, ",".join(cols[table]), select_sql)
area_arr="(ARRAY[%s])[1 + (m.i %% %d)]" % (",".join("'%s'" % a for a in areas), len(areas))
venue_over={'Id':'m.vid','Name':"s.%sName%s || ' ' || m.i" % (Q,Q),'Slug':"s.%sSlug%s || '-load-' || m.i" % (Q,Q),'Area':area_arr,
 'Latitude':'30.0444 + ((m.i % 37) - 18) * 0.01','Longitude':'31.2357 + ((m.i % 41) - 20) * 0.01'}
sql=["BEGIN;",
"CREATE TEMP TABLE vmap AS SELECT i, gen_random_uuid() AS vid FROM generate_series(1,%d) i;" % N,
'CREATE TEMP TABLE src AS SELECT * FROM venues.venues WHERE NOT "IsDeleted" LIMIT 1;',
'CREATE TEMP TABLE pmap AS SELECT m.i, m.vid, p."Id" AS old_pid, gen_random_uuid() AS new_pid FROM vmap m CROSS JOIN venues.pitches p WHERE p."VenueId"=(SELECT "Id" FROM src) AND NOT p."IsDeleted";',
ins('venues', "SELECT %s FROM vmap m CROSS JOIN src s" % sel('venues', venue_over)),
ins('pitches', 'SELECT %s FROM pmap pm JOIN venues.pitches s ON s."Id"=pm.old_pid' % sel('pitches', {'Id':'pm.new_pid','VenueId':'pm.vid'})),
]
for t in ["booking_rules","pitch_weekly_hours","price_rules"]:
    sql.append(ins(t, 'SELECT %s FROM venues.%s s CROSS JOIN vmap m LEFT JOIN pmap pm ON pm.i=m.i AND pm.old_pid=s."PitchId" WHERE s."VenueId"=(SELECT "Id" FROM src) AND NOT s."IsDeleted" AND (s."PitchId" IS NULL OR pm.new_pid IS NOT NULL)' % (sel(t, {'Id':'gen_random_uuid()','VenueId':'m.vid','PitchId':'pm.new_pid'}), t)))
for t in ["operating_schedules","policies"]:
    sql.append(ins(t, 'SELECT %s FROM venues.%s s CROSS JOIN vmap m WHERE s."VenueId"=(SELECT "Id" FROM src) AND NOT s."IsDeleted"' % (sel(t, {'Id':'gen_random_uuid()','VenueId':'m.vid'}), t)))
sql.append("COMMIT;")
sql.append('SELECT (SELECT count(*) FROM venues.venues) venues, (SELECT count(*) FROM venues.pitches) pitches, (SELECT count(*) FROM venues.price_rules) price_rules;')
print("\n".join(sql))
