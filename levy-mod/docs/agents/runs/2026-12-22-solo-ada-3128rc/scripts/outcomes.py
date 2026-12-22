import gzip,json,collections,sys
for path,runs in ((sys.argv[1],('c1','c2','c3')),(sys.argv[2],('d1','d2','d3'))):
    C=collections.defaultdict(collections.Counter); per=collections.defaultdict(collections.Counter)
    for l in gzip.open(path,'rt'):
        c=json.loads(l); k=c['call'].replace('script:',''); C[k][c['outcome']]+=1; per[k][c.get('run')]+=1
        if c['outcome']=='done': per[k][c.get('run')+'_done']+=1
    print('=====',path)
    for k in ['go_to','dig_to','explore','go_near','build_up','bridge_to','climb_rope','climb_out','return_home','mine_until']:
        o=C[k]; n=sum(o.values())
        print(f"{k:12} n={n:3} done={o['done']:3} ({100*o['done']//max(1,n)}%) short={o['ended_short']} stuck={o['stuck']} refused={o['refused']}+busy{o['refused_busy']} cancel/repl={o['cancelled']+o['replaced']} died={o['died']} | per run " + ' '.join(f"{r}:{per[k][r+'_done']}/{per[k][r]}" for r in runs))
