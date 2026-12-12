"""Exhibition catalogue. A span is the longest axis measured in sixteenths."""
from dataclasses import dataclass
from importlib import import_module
import inspect
from .clay import Clay

LABELS = ("Small", "Medium", "Large", "Colossal")
FRAMES = ("Plain", "Braced", "Monument", "Colossus")
LIMITS = (2, 4, 8, 32)
SECTIONS = {
    'den': 'The Den', 'highland': 'High Country', 'aviary': 'The Aviary',
    'tide': 'River and Sea', 'wood': 'Under the Canopy',
    'legend': 'Fabulous Beasts', 'garden': 'Garden Ornaments',
}


@dataclass(frozen=True)
class Work:
    slug: str
    title: str
    # Profile camera angle and elevation in the gallery
    az: int
    el: int
    spans: tuple = (32,64,112,192)

    def pose(self, module, span):
        if module in GROVE:
            import_module('sculptures.'+module)
            return GROVE[module][self.slug](self.spans.index(span),span)
        form = getattr(import_module('sculptures.'+module), self.slug)
        clay = Clay()
        if 'small' in inspect.signature(form).parameters:
            form(clay, small=span<=64)
        else:
            form(clay)
        return clay.fire(span)


# A zero omits a reduced pose whose features do not read at that scale.
EXHIBITS = {
    'den': [
        Work('pounce','Snow Dive - Fox',-23,15,(32,64,120,240)),
        Work('ember','Sleeping Fox',20,27,(32,64,104,176)),
        Work('playbow','Play Bow - Fox',-31,15,(32,64,120,224)),
        Work('greeting','Homecoming - Wolf and Pup',9,16,(32,64,120,224)),
        Work('runners','Running Wolves',-35,23,(0,64,128,288)),
    ],
    'highland': [
        Work('crown','Crowned Stag',-17,9,(32,64,128,512)),
        Work('meadow','Doe and Fawn',-9,14,(0,64,128,240)),
        Work('summit','Summit Ram',-15,13,(32,64,112,192)),
        Work('tempest','Rearing Horse',-30,10,(32,64,128,256)),
        Work('prairie','Prairie Bison',-34,14,(32,64,112,208)),
    ],
    'aviary': [
        Work('watch','Horned Owl',-21,11,(32,64,112,176)),
        Work('aerie','Eagle Landing',-8,11,(0,64,128,512)),
        Work('vow','Swan Vow',4,10,(32,64,128,256)),
        Work('stillwater','Still Water - Heron',-22,9,(0,60,120,240)),
        Work('kingfisher','Kingfisher',-21,13,(32,64,104,176)),
        Work('court','Peacock in Display',-9,8,(0,64,128,288)),
    ],
    'tide': [
        Work('breach','Breaching Whale',-38,10,(0,64,120,240)),
        Work('current','Circling Koi',7,64,(32,64,96,160)),
        Work('raft','Otter and Scallop',24,23,(32,64,112,192)),
        Work('pilgrim','Turtle over Coral',-56,26,(32,64,112,192)),
        Work('upstream','Leaping Salmon',-17,14,(32,64,112,208)),
        Work('spiral','Ammonite',-23,15,(32,64,96,160)),
    ],
    'wood': [
        Work('catch','Salmon Bear',-23,12,(32,64,112,176)),
        Work('tusk','Rooting Boar',-24,13,(32,64,112,192)),
        Work('gatherer','Squirrel and Acorn',-27,12,(32,64,112,176)),
        Work('thistle','Hedgehog',-39,19,(32,64,96,160)),
        Work('frost','Lynx on the Ledge',-27,12,(32,64,112,192)),
        Work('flight','Bounding Hare',-16,15,(0,64,128,224)),
        Work('mushrooms','Snail and Mushrooms',-26,16,(32,64,112,176)),
        Work('badger','Badger',-30,16,(32,64,96,192)),
    ],
    'legend': [
        Work('drake','High Crag Dragon',-14,11,(0,64,128,288)),
        Work('nine','Nine-Tailed Fox',6,12,(32,64,128,256)),
        Work('gryphon','Gryphon',-35,14,(32,64,112,192)),
        Work('leviathan','River Dragon',-23,12,(0,64,128,224)),
        Work('unicorn','Resting Unicorn',-33,13,(32,64,112,192)),
    ],
    'garden': [
        Work('gate','Fox Moon Gate',7,9,(0,64,128,256)),
        Work('nocturne','Wolf Moon Relief',-8,9,(32,64,128,224)),
        Work('luna','Hare and Crescent',5,12,(32,64,112,224)),
        Work('lantern','Raven Lantern',-18,13,(32,64,112,176)),
        Work('lotus','Frog on a Lotus',-15,24,(32,64,96,160)),
    ]
}


GROVE = {}

def register(module, title, slug, label, maker, az=-17, el=16, spans=(32,64,112,192)):
    assert slug.isalnum() and all(w.slug!=slug for works in EXHIBITS.values() for w in works)
    SECTIONS[module]=title
    EXHIBITS.setdefault(module,[]).append(Work(slug,label,az,el,spans))
    GROVE.setdefault(module,{})[slug]=maker

for _module in ('altars','petals','spirit','tracks','relics','wilds','hollows'):
    import_module('sculptures.'+_module)

def designs():
    for mod, works in EXHIBITS.items():
        for work in works:
            for tier, span in enumerate(work.spans):
                if span:
                    yield mod, work, tier, span


INLAYS = {
    'pounce': ['bauxite','whitemarble','slate'],
    'court': ['greenmarble','limestone','sandstone','slate','whitemarble'],
    'kingfisher': ['greenmarble','bauxite','whitemarble','slate'],
}
