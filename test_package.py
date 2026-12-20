import io, json, tempfile, unittest, zipfile
from pathlib import Path
from package import ccx

class PackageTest(unittest.TestCase):
    def test_variants_keep_one_panel_identity(self):
        with tempfile.TemporaryDirectory() as tmp:
            d=Path(tmp)
            (d/'manifest.json').write_text(json.dumps({'id':'com.bavouille.searchouille','name':'Searchouille',
                'version':'0.1.0','main':'index.html','host':{'app':'premierepro','minVersion':'25.6.0'},
                'entrypoints':[{'type':'panel','id':'palette','label':{'default':'Searchouille'}}]}))
            (d/'index.html').write_text('<title>Searchouille</title>')
            (d/'main.js').write_text('const identity = true;')
            (d/'brand.js').write_text("window.PROVOUILLE_BRAND='Searchouille';")
            (d/'tests').mkdir(); (d/'tests'/'fixture.txt').write_text('private fixture')
            a,am=ccx(d); b,bm=ccx(d,True)
            self.assertEqual(am['id'],bm['id'])
            self.assertEqual(am['entrypoints'][0]['id'],bm['entrypoints'][0]['id'])
            self.assertEqual(bm['entrypoints'][0]['label']['default'],'Provouille')
            with zipfile.ZipFile(io.BytesIO(a)) as za, zipfile.ZipFile(io.BytesIO(b)) as zb:
                self.assertEqual(za.read('main.js'),zb.read('main.js'))
                self.assertNotEqual(za.read('brand.js'),zb.read('brand.js'))
                self.assertEqual(sorted(zb.namelist()),['brand.js','index.html','main.js','manifest.json','product-icon.svg'])
                self.assertIn(b'Provouille',zb.read('index.html'))

if __name__=='__main__': unittest.main()
