// Canonical SHA-256 fingerprints for V12C1 volumes and optional card fallback.
namespace Tsukimi.NavalFX {
internal static class AssetIdentity {
    internal static string Get(int tile,string name,bool bounds){
        switch(tile+"/"+name){
        case "256/Shell": return bounds?"5ec8f0ebfeee90fc505854058213984358498c80a2d0ac10e90f3c6551fd2210":"972c63562f5f5b35ecfc5a8e42707a3d138d916d4a9caf7745086a5b7508c6b4";
        case "256/Bomb":  return bounds?"30fba52bc42a51fa882a3f1bf10132b3bd243336f0092019601d9485080c9c97":"fd34caace2dfb4ce8b80125775bf3238402966d95750115e0978290bcf5c7e6d";
        case "256/Heavy": return bounds?"bd5678ca22eaca24aa4357f375239688d261db5708e3e34e5daf522b25ea194b":"07629337b7a962a1d9ea11863eb1f1f557dda87dbdf0c5e3d689895b746995ac";
        case "512/Shell": return bounds?"6ef78e2e197786d56a21939c7218b2a9e68421b3096603121827b60be15080f0":"323105b9661a16919db675fb06f38a19d8cb60787a167dcc1e31cf7dca492658";
        case "512/Bomb":  return bounds?"37601a44aa9a21c839fd9ef088f2effb642cc2882b27f2c3feb1e00b4cfaf43d":"2fb78f6ef786c7122d8a68b91b53b37f3f8d10894065add2a22bce947c61d832";
        case "512/Heavy": return bounds?"3468f56ee2420afe8dc5659843e5f137105cde6e8d1de522d3ecd0dfdfb1c832":"49b94cd1a20790fdc00d43d2b8ffa365718bce9a0b5f82bddc39e072274719c5";
        default: return "";
        }
    }
    internal static string GetVolume(int tile,int id){switch(id){
        case 0:return tile==256?"f3ccfcbe0f43c1951861854111bc1302d1dd7cbc4b6af7f27f16dd3897a808a0":tile==512?"c9d958e3f16f704474636b14652b15d1854174006a1945ab12c072727259f5bf":"";
        case 1:return tile==256?"c9c88a84d44361f941e5a8184590f95b1d2262278cd64509c8012b6e07629b91":tile==512?"0b91203daae0381438d568e37875c57e27435daf15ef0e49b409bd0de4c4c0ae":"";
        case 2:return tile==256?"0b1acf42e5e1ea5b9a0900e64b6a1888a350d283c856f99bac7c66611f8a0c13":tile==512?"d48322f233ab517d0540341057deed3bfe533a3dd74b7c451a66a08b3941c372":"";
        case 3:return tile==256?"1896a58e1f9d1aca27991e4465e898e7dbebc7567af329937bc9e13767ddf877":tile==512?"f5eb113a346e29903733159a216f0b620f22c55f0e65bda2573f1a9c06afcc2d":"";
        case 4:return tile==256?"d0a30efed6f039342d319a5d5b64d260ec43c01e38fb7acfdc67577b3c8b9d05":tile==512?"3c06c61a4dbe23ea26cf55f60f40d20aa1baf818025ed0cf73457864af0c0575":"";
        case 5:return tile==256?"54434288eca4079f59ac5713b8b2e81c6e7bc805a2806c775d8fe934810553f0":tile==512?"1c262c9ca8ef484fecc9fdc82fe6df148fa938c67d334f50d9f5ca69b9f419c3":"";
        case 6:return tile==256?"cfe66b9100e177070f86df2308d83febffedbc43b275e699f58e0d8c78663386":tile==512?"b5cd835ac6d6799e22ab7f6b895a3dba9a8044f52100f7ecee61451aa906cde9":"";
        case 7:return tile==256?"ce50df07229ba71e3862135e7a2d7280f7588c618c24041b19dfd179023801f4":tile==512?"a930ad5ae30ef85e2b404385820ec3aab881485d336ef4e22fe38bd80cc35bbe":"";
        case 8:return tile==256?"a540c2bf5d5a9b66e7bc3ac333139031dfd16b42e3361a14981e652cdf98c96e":tile==512?"3c477ab33ba4b7b7a16094a9883f25854b4b88153704fdcd45d9c779a9fc8759":"";
        case 9:return tile==256?"27f8c99de29e06e7f5c4d58a2c7da0272a89f29fc81c5227e53c96eabdee33ea":tile==512?"9115abf9d1149e91c7c6ba56765defae465fc3df5bef1029bde4d6c3e5578bff":"";
        case 10:return tile==256?"f0cf4227e9b8c005d754f2e300d36c7448af458efd1d3cf8edb98128d63e21ba":tile==512?"1cf759fe5ec27634c7d9ffa4a56ed98d25b116a7976aced3a656c1bdba74c5db":"";
        case 11:return tile==256?"8a14c7247bcf24963d2c176dd1d8dfdbf4f0cf1d591dd054399a0dbf5c2a4be1":tile==512?"fb604c85150be9dd692640c31839e39ac2262613333c444343cf1346caaefcf5":"";
        case 12:return tile==256?"6ada30cdcbd348b823b175ee42682c41a05916814adb713e15558dd60dfe0cc1":tile==512?"457a68df304fbd46f39f6aeebe5028b42ed853630863cf8cd59fa556f4ea6c5a":"";
        default:return "";}}
    internal static string GetDrops(int tile,int id){switch(id){
        case 0:return tile==256?"061450ae95daf042d17fba95a9d8f6f9925b8d4f93ce8ed0d4acf3d239531a08":tile==512?"e82387a53fb5867ae38e7cd62fd749bad9533f6980a8c00ae6ef68491f7a3928":"";
        case 1:return tile==256?"0b29488d9eaa283aaf45884c52ee29ef7dc83ba634b84cb3c5dc0f6e40c0adc3":tile==512?"93940854c81d29b67a9a0bcb7e474e75a9f405fb72b75ed171287ecd5004ddd5":"";
        case 6:return tile==256?"1783f9a1f9b4a418e570dc6ef4abf6b19d7801e6638d37d0c096ed19f2ab2f9e":tile==512?"fafd7e2e1b7cedba5122cd6b1092f6d25d878a41209197ad656d1552ab693922":"";
        case 7:return tile==256?"be1025408e815a2c0cfaa9655ba951f00d7dada10c4f8c8779de2e803c509b2c":tile==512?"4f424113812e0bdd4c3f2c5042dc1de8361ef94ff15996ccce70899d49cefb5b":"";
        case 8:return tile==256?"357ec38b96ae84eca7e1079b9c0d15ecbe9423c113ea4354e5aaeaa7e7fd644c":tile==512?"feb52f606f8a62a091e20bc9f3fd9fc242b6bf757fbd788763c009b3e3809970":"";
        case 9:return tile==256?"242df82c9d4f215768743b7535b5131f4cda3bf6d0bfc593424e8e5944de3b32":tile==512?"bff7d97c1a57495d17ca9687ffa94c286cf750fb466f1c0347eec4b987f6bde5":"";
        default:return "";}}
}}
