#!/usr/bin/env python3
"""Smoke check a verified, locally built, extracted FreeHearthstone release. No game launch or new online identity."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import queue
import threading

def check(condition, hint):
    if not condition:
        raise RuntimeError(hint)

def direct(cli,*arguments,stdin=None):
    p=subprocess.run([str(cli),*arguments],input=stdin,timeout=90,capture_output=True,encoding='utf-8')
    if p.returncode not in (0,2):
        raise RuntimeError(f'CLI exited {p.returncode} {p.stderr[:100]}')
    result=json.loads(p.stdout)
    check(result.get('ok')==(p.returncode==0),'CLI status')
    return result

def rpc(cli):
    p=subprocess.Popen([str(cli),'mcp'],stdin=subprocess.PIPE,stdout=subprocess.PIPE,
                        stderr=subprocess.DEVNULL,encoding='utf-8',bufsize=1)
    messages=queue.Queue()
    def drain():
        for line in p.stdout: messages.put(line)
        messages.put('')
    threading.Thread(target=drain,daemon=True).start()
    ticket=0
    def request(method,params=None,notification=False):
        nonlocal ticket
        ticket+=1
        data={'jsonrpc':'2.0','method':method,'params':params or {}}
        if not notification:data['id']=ticket
        p.stdin.write(json.dumps(data,ensure_ascii=False)+'\n')
        p.stdin.flush()
        if notification:return
        try:raw=messages.get(timeout=45)
        except queue.Empty:raise RuntimeError('MCP timed out before EOF') from None
        check(raw,'MCP unexpected EOF')
        row=json.loads(raw)
        check(row['id']==ticket and row['jsonrpc']=='2.0','MCP id or version')
        return row
    def tool(name,args=None,ok=True):
        response=request('tools/call',{'name':name,'arguments':args or {}})['result']
        check(response['isError']!=ok,'wrong MCP error status: '+name)
        value=response['structuredContent']
        check(json.loads(response['content'][0]['text'])==value,'text/structured drift')
        return value['result' if ok else 'error']
    try:
        check(request('tools/list')['error']['code']==-32002,'uninitialized')
        init=request('initialize',{'protocolVersion':'2025-11-25','capabilities':{},
                     'clientInfo':{'name':'fh-selftest','version':'1'}})['result']
        check(init['protocolVersion']=='2025-11-25' and not init['capabilities']['tools']['listChanged'],'bad handshake')
        request('notifications/initialized',notification=True)
        tools=request('tools/list')['result']['tools']
        info=tool('system_info')
        check({t['name'] for t in tools}==set(info['tools']) and len(tools)==len(info['tools']),'registry drift')
        check(all(t['inputSchema']['additionalProperties']==False and 'readOnlyHint' in t['annotations'] for t in tools),'schema')
        check(request('ping')['result']=={},'ping')
        check(request('not/a/method')['error']['code']==-32601,'unknown method')
        check(tool('unknown',ok=False)=='unknown_tool','unknown tool')
        check({'game_puzzle_status','game_puzzle_action'} <= set(info['tools']), 'live puzzle controls missing')
        check(tool('game_puzzle_action',{'action':'act','revision':'not-a-revision','option':0},False)=='invalid_arguments',
              'stale live puzzle command')
        check(tool('game_puzzle_action',{'action':'invite','revision':'f'*32},False)=='invalid_arguments',
              'live puzzles must never send invitations')
        check(tool('game_puzzle_action',{'action':'start','key':'../outside','revision':'f'*32},False)=='invalid_arguments',
              'live command must not accept paths')
        check(tool('launcher_open',{'page':'x','src':'test'},False)=='invalid_arguments','arbitrary arguments')
        for q,card,dbf,label in [('日蚀','DMF_058',61450,'日蚀'),('ICC_221','ICC_221',42665,'吸血药膏')]:
            entry=tool('card_search',{'query':q})['cards'][0]
            check((entry['id'],entry['dbf'],entry['name'],entry['wild'],entry['standard'])==
                  (card,dbf,label,True,False),'official name or legality')
        check(tool('deck_check',{'mode':'wild_ranked','code':'invalid'},False)=='invalid_deck_code','bad deck')
        check(tool('deck_check',{'mode':'wild_casual','code':'invalid'},False)=='invalid_deck_code','Wild casual accepts deck checks')
        for card,expected in [('ICC_221','使你的武器获得吸血。'),('CORE_ICC_221','使你的武器获得吸血。'),
                              ('ICC_221e','拥有吸血。')]:
            rule=tool('card_search',{'query':card})['cards'][0]
            check(rule['id']==card and rule['rules_text']==expected and rule['lifesteal_duration']=='weapon','weapon duration/text')
        print("PASS release MCP weapon-bound duration, base card, Core printing and enchantment text")
        skin=tool('card_search',{'query':'121643'})['cards'][0]
        check(skin['id']=='HERO_03bg' and skin['name']=='苔丝·格雷迈恩' and skin['hero_portrait']
              and skin['canonical_id']=='HERO_03' and not skin['wild'],'portrait identity')
        gear=tool('card_search',{'query':'TTN_922'})['cards'][0]
        check(gear['wild_collection'] and gear['wild'] and gear['name']=='换挡漂移'
              and gear['dbf']==97215,'Wild collection and admission')
        for card,dbf in [('BOT_914',50477),('DAL_800',56047),('TOY_700',104819)]:
            special=tool('card_search',{'query':card})['cards'][0]
            check(special['id']==card and special['dbf']==dbf and special['wild_collection']
                  and special['wild'] and not special['standard'],'one-card deck identity and format '+card)
        coin=tool('card_search',{'query':'GAME_005'})['cards'][0]
        check(coin['dbf']==1746 and not coin['wild_collection'] and not coin['wild'] and not coin['standard'],
              'token is neither collectible nor a main-deck card')
        fixtures=Path(__file__).resolve().parents[1]/'tests'/'deck-codes'
        source=json.loads((fixtures/'latest-wild-decks.json').read_bytes())['decks']
        expected={row['key']:row for row in json.loads((fixtures/'expected-260747.json').read_bytes())['decks']}
        check(len(source)==len(expected)==17,'feedback deck count drift')
        for row in source:
            reference=expected[row['id']]
            arguments={'mode':'wild_ranked','code':row['code']}
            report=tool('deck_diagnose',arguments)
            check(report['blocked_copies']==0 and report['count']==reference['mainCopies']
                  and report['sideboards']==reference['sideboardCopies'], 'missing main or sideboard '+row['id'])
            check(report['playable'],'feedback deck admission '+row['id']+' '+str(report.get('error')))
            result=tool('deck_check',arguments)
            check(result['playable'] and result['count']==report['count'] and result['sideboards']==report['sideboards'],
                  'inconsistent deck checks '+row['id'])
        print('PASS extracted client MCP: 17 feedback decks, lossless main and sideboard counts, three special openings')
        if os.environ.get('FREE_TEST_DECK'):
            args={'mode':'wild_ranked','code':os.environ['FREE_TEST_DECK']}
            admission=tool('deck_check',args)
            report=tool('deck_diagnose',args)
            check(admission['playable'] and admission['hero']=='HERO_03' and admission['portrait']=='HERO_03bg'
                  and report['playable'] and report['count']==30 and report['blocked_copies']==0
                  and report['hero_dbf']==121643 and len(report['cards'])==20,'reported Wild deck')
            print("PASS release MCP 30/30, 20 card IDs, no pending effects, portrait 121643")
        items=tool('puzzle_list')['items']
        check(len(items)==14 and sum(r['goal']=='survive' for r in items)==5,'example library')
        doc=tool('puzzle_template',{'key':'01-sunrise'})['document']
        export=tool('puzzle_export',{'document':doc})
        state=tool('puzzle_validate',{'document':export['share']})
        check(state['id']==export['id'] and state['path']==[],'share id')
        original=state
        for card in ('DMF_058','CS2_008'):
            source=next(c['entity_id'] for c in state['player']['hand'] if c['card_id']==card)
            target=state['player']['opponent']['hero']['entity_id']
            index=next(i for i,o in enumerate(state['options']) if o['source_entity_id']==source
                     and o['target_entity_id'] in (0,target))
            state=tool('puzzle_play',{'document':export['share'],'id':state['id'],'path':state['path'],'option':index})
        check(state['status']=='solved','puzzle did not solve')
        check(tool('puzzle_view',{'key':'01-sunrise','id':state['id'],'path':state['path']})==state,'replay drift')
        check(tool('puzzle_play',{'key':'01-sunrise','id':'wrong','path':[],'option':0},False)=='stale_puzzle','id guard')
        check(tool('puzzle_play',{'key':'01-sunrise','id':original['id'],'path':[],'option':65000},False)=='illegal_option','bounds')
        augmented=tool('puzzle_add_card',{'document':doc,'seat':1,'zone':'deck','card':'CS2_120'})
        check(augmented['id']!=state['id'] and augmented['document']['one']['deck']==['CS2_120'],'custom card')
        check(tool('network_puzzle',{'endpoint':'203.0.113.1:1234'},False)=='private_server_required','remote target guard')
        print(f'PASS MCP interactive handshake, {len(tools)} tools, schema, policy errors, official names, {len(items)} examples, solution {state["path"]}')
    finally:
        p.stdin.close()
        try:p.wait(timeout=12)
        except subprocess.TimeoutExpired:
            p.terminate()
            raise RuntimeError('MCP did not exit after EOF')
    check(p.returncode==0,'MCP process status')

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('folder',type=Path)
    args=ap.parse_args()
    folder=args.folder.resolve()
    exe=folder/'FreeHearthstone.exe'
    cli=folder/'fh.exe'
    check(not subprocess.run([str(exe),'--self-test'],timeout=100).returncode,'setup bundle')
    info=direct(cli,'info')['result']
    check(info['cards']>17000 and info['puzzles']==14,'bad runtime')
    check(direct(cli,'card','日蚀')['result']['cards'][0]['id']=='DMF_058','CLI unicode')
    check(direct(cli,'call','card_search','--stdin',stdin='{"query":"吸血药膏"}')['result']['cards'][0]['id']=='ICC_221','stdin')
    print(f'PASS Windows setup, CLI, {info["version"]}, cards={info["cards"]}, engine={info["engine"]}')
    rpc(cli)
    print('PASS sha256='+hashlib.sha256(exe.read_bytes()).hexdigest())

if __name__=='__main__':
    main()
