# filestructure_tree.py [--check | --write]: rebuilds the script trees in docs/filestructure.md from the package folders
# (folders first, then files, case-insensitive; .meta files and dot folders left out). --check prints the difference.
import os,sys,re
import os
repo=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','..'))
def tree(root):
    out=[root+'/']
    def walk(path,prefix):
        entries=[e for e in os.listdir(path) if not e.endswith('.meta') and not e.startswith('.')]
        dirs=sorted([e for e in entries if os.path.isdir(os.path.join(path,e))],)
        files=sorted([e for e in entries if not os.path.isdir(os.path.join(path,e))],)
        items=[(d,True) for d in dirs]+[(f,False) for f in files]
        for i,(name,isdir) in enumerate(items):
            last=i==len(items)-1
            out.append(prefix+('└── ' if last else '├── ')+name+('/' if isdir else ''))
            if isdir: walk(os.path.join(path,name),prefix+('    ' if last else '│   '))
    walk(os.path.join(repo,root),'')
    return '\n'.join(out)
p=os.path.join(repo,'docs/filestructure.md')
s=open(p).read()
blocks=re.findall(r'```text\n(.*?)```',s,re.S)
new=s
for b in blocks:
    root=b.split('\n')[0].rstrip('/')
    g=tree(root)+'\n'
    if '--check' in sys.argv:
        import difflib
        print('\n'.join(difflib.unified_diff(b.split('\n'),g.split('\n'),lineterm='',n=0)))
    new=new.replace('```text\n'+b+'```','```text\n'+g+'```')
if '--write' in sys.argv: open(p,'w').write(new)
