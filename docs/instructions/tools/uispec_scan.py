# uispec_scan.py <Editor folder>: prints, per script, the UI text it finds (FILE <path>, then "Method | kinds (count, lines)").
# Used by uispec_renumber.py; read its output to write or check rows of docs/ui-languagespec.md. It misses text built
# from variables in some forms, so a row may list more than it finds; never shorten a row only because it did.
import re,os,sys,collections
root=sys.argv[1] if len(sys.argv) > 1 else '.'
os.chdir(root)
root='.'
kinds=[
 ('Menu entries',r'\[MenuItem\('),
 ('Window titles',r'titleContent|GetWindow<[^>]*>\(\s*"|GetWindow\([^)]*"|new GUIContent\([^)]*\)\s*;\s*//title'),
 ('Tabs and toolbars',r'Toolbar\(|Tabs\s*=|static readonly string\[\]\s*\w*Tab'),
 ('Dialogs',r'DisplayDialog'),
 ('Progress bars',r'DisplayProgressBar|DisplayCancelableProgressBar'),
 ('Help boxes',r'HelpBox\('),
 ('Context menu items',r'AddItem\(|AddDisabledItem\('),
 ('Buttons',r'Button\(\s*(new GUIContent\()?\s*(\$)?"'),
 ('Toggles',r'Toggle(Left)?\(\s*(new GUIContent\()?\s*(\$)?"'),
 ('Field labels',r'EditorGUILayout\.(?!LabelField|HelpBox|Toggle|BeginHorizontal|EndHorizontal|Space|BeginVertical|EndVertical|BeginScrollView|EndScrollView|Separator|GetControlRect|BeginFoldoutHeaderGroup|EndFoldoutHeaderGroup)\w+\(\s*(new GUIContent\()?\s*(\$)?"|PrefixLabel\(\s*(\$)?"'),
 ('Foldouts',r'Foldout(HeaderGroup)?\([^"]*"'),
 ('Labels',r'(LabelField|GUILayout\.Label|GUI\.Label|EditorGUI\.LabelField)\([^)]*"'),
 ('Tooltips',r'new GUIContent\([^)]*"[^"]*"\s*,\s*"|tooltip\s*='),
 ('Notifications',r'ShowNotification\('),
]
sig=re.compile(r'^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|static|override|virtual|async|unsafe|new|partial|sealed|abstract|extern)\s+)*[\w<>\[\],.? ]+\s+(\w+)\s*\([^;]*$')
cls=re.compile(r'\b(class|struct)\s+(\w+)')
kw={'if','for','foreach','while','switch','using','return','catch','lock','new','else','case','throw','get','set','when'}
LIT=re.compile(r'"((?:[^"\\]|\\.)*)"')
def visible(t): return any(re.search(r'[A-Za-z]{2,}',x) for x in LIT.findall(t))
menu_const=re.compile(r'const string \w+\s*=\s*"(Tools|Assets|GameObject|CONTEXT)/')
prod=[
 re.compile(r'(const|static readonly) string(\[\])? (Title|DisplayName|CloudflareWarning|Unsupported|ListNames|ModeNames)\b'),
 re.compile(r':\s*base\(\s*\$?"'),
 re.compile(r'\b(error|status|problem|summary|message|planError|result|tagProblem|mappingProblem|Note|sourceProblem|previewProblem|lastRun)\s*=\s*\$?"'),
 re.compile(r'\b(Notes|issues|Errors|Warnings|Problems|Suspects)\.Add\(\s*\$?"|\.Note\(\s*\$?"'),
 re.compile(r'throw new (?!Argument)\w*Exception\(\s*\$?"'),
]
pmeth=re.compile(r'string (Problem|RendererError|LoopError|CrossJobError|ChainError|GenerateError|GenerationError|ValidateTag|ValidateName|OptionsError|Validate|AnimationPathError|AvatarError)\(')
skip={'./Debug/MenuMockupFile.cs','./AvatarMigrator/AvatarMigratorYaml.cs'}
out=collections.OrderedDict()
for dp,dn,fn in os.walk('.'):
  for f in sorted(fn):
    if not f.endswith('.cs'):continue
    p=os.path.join(dp,f)
    if p in skip: continue
    rel=p[2:]
    src=open(p,encoding='utf-8-sig').read().split('\n')
    method=None;cur=None;res=collections.OrderedDict();depth=0;pdepth=None
    for i,s in enumerate(src):
      if s.strip().startswith('//'):continue
      m=cls.search(s)
      if m: cur=m.group(2)
      ms=sig.match(s)
      if ms and ms.group(1) not in kw and '=' not in s.split('(')[0] and not re.search(r'\b(new|return|else|await|throw)\s+\w*\s*'+ms.group(1)+r'\s*\(',s): method=ms.group(1)
      if pmeth.search(s): pdepth=depth
      t=s+(src[i+1] if s.rstrip().endswith(('(',',','=','+')) else '')+(src[i+2] if s.rstrip().endswith(('(',',','=','+')) and src[i+1].rstrip().endswith(('(',',','=','+')) else '')
      kind=None
      if re.search(r'\[MenuItem\(',s) and visible(t): kind='Menu entries'
      elif menu_const.search(s) or (rel in ('UI/RiryToolsMenuBar.cs','UI/RiryToolsRightClickMenu.cs') and re.search(r'const string \w+\s*=\s*"',s) and 'https://' not in s): kind='Menu entries'
      else:
        for k,r in kinds:
          if k=='Menu entries':continue
          if re.search(r,s):
            if visible(t): kind=k
            break
        if kind is None and visible(t) and (any(r.search(s) for r in prod) or (pdepth is not None and re.search(r'return\s+\$?"',s))):
          kind='Text shown through a variable'
      depth+=s.count('{')-s.count('}')
      if pdepth is not None and depth<=pdepth and '}' in s: pdepth=None
      if kind:
        key='attributes and constants' if kind=='Menu entries' else (method or cur or '(type)')
        res.setdefault(key,collections.OrderedDict()).setdefault(kind,[]).append(i+1)
    if res: out[rel]=res
for rel,res in out.items():
  print('FILE',rel)
  for meth,ks in res.items():
    print('  ',meth,'|',', '.join(f'{k} ({len(v)}, lines {v[0]}-{v[-1]})' if len(v)>1 else f'{k} (1, line {v[0]})' for k,v in ks.items()))
