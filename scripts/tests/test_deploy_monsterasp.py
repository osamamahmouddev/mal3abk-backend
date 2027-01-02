import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
spec=importlib.util.spec_from_file_location('deploy', Path(__file__).resolve().parents[1] / 'deploy_monsterasp.py')
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
class FakeFtp:
    def __init__(self,files,fail=False): self.files=files; self.fail=fail
    def mlsd(self,root):
        prefix=root.rstrip('/')+'/'
        result={}
        for path in self.files:
            if path.startswith(prefix):
                rest=path[len(prefix):];name=rest.split('/')[0]
                result[name]={'type':'dir' if '/' in rest else 'file'}
        return iter(result.items())
    def retrbinary(self,command,callback): callback(self.files[command[5:]])
    def storbinary(self,command,source):
        path=command[5:];self.files[path]=source.read()
        if self.fail and path.endswith('NewDependency.dll'):
            self.fail=False
            raise OSError('simulated upload interruption')
    def delete(self,path): del self.files[path]
    def mkd(self,path): pass
    def close(self): pass
class DeploymentTests(unittest.TestCase):
    def run_case(self,apply=False,fail=False,health=True):
        temporary=tempfile.TemporaryDirectory();self.addCleanup(temporary.cleanup)
        root=Path(temporary.name);publish=root/'publish';publish.mkdir()
        for name,body in [('Malabak.Api.dll',b'new'),('NewDependency.dll',b'new dependency'),('appsettings.Production.json',b'local config'),('web.config',b'local web')]: (publish/name).write_bytes(body)
        files={'/wwwroot/Malabak.Api.dll':b'old','/wwwroot/web.config':b'live web','/wwwroot/appsettings.Production.json':b'live config'}
        ftp=FakeFtp(files,fail)
        argv=['deploy','--publish-dir',str(publish),'--backup-dir',str(root/'backup')]+(['--apply'] if apply else [])
        with patch.object(sys,'argv',argv),patch.object(m,'connect',return_value=ftp),patch.object(m.time,'sleep'),patch.object(m,'ready',return_value=health),patch('sys.stdout',new=io.StringIO()):
            if fail or (apply and not health):
                with self.assertRaises((OSError,RuntimeError)):m.main()
            else:m.main()
        self.assertNotIn('/wwwroot/app_offline.htm',files)
        self.assertEqual(files['/wwwroot/web.config'],b'live web')
        self.assertEqual(files['/wwwroot/appsettings.Production.json'],b'live config')
        return files
    def test_preflight_is_read_only(self):self.assertEqual(self.run_case()['/wwwroot/Malabak.Api.dll'],b'old')
    def test_successful_upload(self):self.assertEqual(self.run_case(True)['/wwwroot/Malabak.Api.dll'],b'new')
    def test_partial_upload_rolls_back(self):
        files=self.run_case(True,True);self.assertEqual(files['/wwwroot/Malabak.Api.dll'],b'old');self.assertNotIn('/wwwroot/NewDependency.dll',files)
    def test_failed_health_rolls_back(self):self.assertEqual(self.run_case(True,health=False)['/wwwroot/Malabak.Api.dll'],b'old')
if __name__ == "__main__":
    unittest.main()
