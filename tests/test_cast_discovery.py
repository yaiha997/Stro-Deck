import sys, types, unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
pkg = types.ModuleType('pychromecast')
dial = types.ModuleType('pychromecast.dial')
dial.get_device_info = lambda *a, **kw: None
sys.modules['pychromecast'] = pkg
sys.modules['pychromecast.dial'] = dial
import cast_discovery as discovery
class DiscoveryTests(unittest.TestCase):
    def test_identity(self):
        target = '11111111-1111-1111-1111-111111111111'
        other = '22222222-2222-2222-2222-222222222222'
        def lookup(host, local):
            if host.endswith('.8'): return dict(host=host, uuid=target)
            if host.endswith('.9'): return dict(host=host, uuid=other)
        self.assertEqual(discovery.discover('192.168.137.1','255.255.255.0','192.168.137.9',target,lookup),[dict(host='192.168.137.8',uuid=target)])
        self.assertEqual(discovery.discover('192.168.137.1','255.255.255.0','','33333333-3333-3333-3333-333333333333',lookup),[])
        self.assertEqual(discovery.discover('192.168.137.1','255.255.0.0','','',lookup),[])
if __name__ == '__main__': unittest.main()
