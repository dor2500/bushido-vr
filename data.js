// Exact game data mirrored from WeaponCatalog.cs, TargetShapes.cs, StageBuilder.cs and GameDirector.cs

export const WEAPON_CATEGORIES = [
  { id: 'all', label: 'הכל (25)' },
  { id: 'katana', label: 'משפחת הקטאנה (9)' },
  { id: 'knife', label: 'סכינים (5)' },
  { id: 'sword', label: 'חרבות אחרות (6)' },
  { id: 'legendary', label: 'אגדיות (5)' },
];

export const WEAPONS = [
  // Katana family (9)
  {
    id: 'katana', cls: 'katana', clsHe: 'קטאנה', name: 'קטאנה',
    desc: 'החרב הקלאסית של הסמוראי: מאוזנת, חדה וסלחנית במידה.',
    length: 0.81, mass: 1.1, sharp: 0.82, control: 0.72, accent: '#C8362B',
  },
  {
    id: 'uchigatana', cls: 'katana', clsHe: 'קטאנה', name: 'אוצ׳יגטאנה',
    desc: 'קצרה וקלה מהקטאנה, נולדה לשליפה מהירה ולחיתוך באותה תנועה.',
    length: 0.75, mass: 0.95, sharp: 0.78, control: 0.77, accent: '#3E6B4F',
  },
  {
    id: 'wakizashi', cls: 'katana', clsHe: 'קטאנה', name: 'ואקיזאשי',
    desc: 'החרב הקצרה שלא עוזבת את החגורה. זריזה מאוד, אבל צריך להתקרב.',
    length: 0.57, mass: 0.65, sharp: 0.75, control: 0.86, accent: '#D98A2B',
  },
  {
    id: 'tachi', cls: 'katana', clsHe: 'קטאנה', name: 'טאצ׳י',
    desc: 'חרב פרשים ארוכה ומקומרת. חותכת עמוק בתנועות רחבות.',
    length: 0.90, mass: 1.3, sharp: 0.87, control: 0.62, accent: '#D4A73A',
  },
  {
    id: 'nodachi', cls: 'katana', clsHe: 'קטאנה', name: 'נודאצ׳י',
    desc: 'חרב שדה ענקית. כבדה ואיטית, אבל כמעט שום דבר לא עוצר אותה.',
    length: 1.13, mass: 2.1, sharp: 0.96, control: 0.45, accent: '#6B1F2A',
  },
  {
    id: 'ninjato', cls: 'katana', clsHe: 'קטאנה', name: 'נינג׳אטו',
    desc: 'להב ישר וקצר עם מגן מרובע. פשוטה, שקטה ומדויקת.',
    length: 0.68, mass: 0.8, sharp: 0.72, control: 0.88, accent: '#4B4F5C',
  },
  {
    id: 'shirasaya', cls: 'katana', clsHe: 'קטאנה', name: 'שירסאיה',
    desc: 'להב משובח בידית עץ חשופה, בלי מגן. חדה להפליא, אבל קשה לאחוז בה ביציבות.',
    length: 0.805, mass: 0.9, sharp: 0.91, control: 0.57, accent: '#E8D3A2',
  },
  {
    id: 'black_blade', cls: 'katana', clsHe: 'קטאנה', name: 'הלהב השחור',
    desc: 'פלדה שחורה עם קו חיסום אדום. חדה וכבדה, ולא סולחת על זווית עקומה.',
    length: 0.84, mass: 1.35, sharp: 0.93, control: 0.52, accent: '#D5202A',
  },
  {
    id: 'iaito', cls: 'katana', clsHe: 'קטאנה', name: 'איאיטו',
    desc: 'חרב אימונים קהה. דורשת מהירות אמיתית, אבל סולחת כמעט על כל זווית.',
    length: 0.80, mass: 0.85, sharp: 0.35, control: 0.97, accent: '#4A7FB5',
  },

  // Knives (5)
  {
    id: 'tanto', cls: 'knife', clsHe: 'סכין', name: 'טאנטו',
    desc: 'פגיון סמוראים. קטן, חד ומדויק, לחיתוכים מקרוב.',
    length: 0.355, mass: 0.32, sharp: 0.80, control: 0.90, accent: '#8E3B6D',
  },
  {
    id: 'kunai', cls: 'knife', clsHe: 'סכין', name: 'קונאי',
    desc: 'להב עלה דו־צדדי עם טבעת. קליל ופראי, חותך לשני הכיוונים.',
    length: 0.23, mass: 0.26, sharp: 0.60, control: 0.88, accent: '#59616E',
  },
  {
    id: 'gyuto', cls: 'knife', clsHe: 'סכין', name: 'סכין שף',
    desc: 'סכין מטבח יפנית מפלדה מקופלת. מלכת הפירות, אבל קשה לה עם חומרים קשים.',
    length: 0.31, mass: 0.24, sharp: 0.88, control: 0.80, accent: '#2F7E8C',
  },
  {
    id: 'bowie', cls: 'knife', clsHe: 'סכין', name: 'סכין בואי',
    desc: 'סכין ציד רחבה וכבדה. מכה חזק יותר מכל סכין אחרת, על חשבון הדיוק.',
    length: 0.335, mass: 0.55, sharp: 0.84, control: 0.70, accent: '#9A5B2C',
  },
  {
    id: 'karambit', cls: 'knife', clsHe: 'סכין', name: 'קרמביט',
    desc: 'טופר מעוקל עם טבעת לאצבע. קצרה מכולן, אבל היד שולטת בה לגמרי.',
    length: 0.19, mass: 0.20, sharp: 0.68, control: 0.95, accent: '#3FA66B',
  },

  // Other swords (6)
  {
    id: 'longsword', cls: 'sword', clsHe: 'חרב', name: 'חרב ארוכה',
    desc: 'חרב אבירים ישרה בעלת שני להבים. טווח מצוין ומשקל שמרגישים.',
    length: 0.98, mass: 1.5, sharp: 0.76, control: 0.70, accent: '#35589C',
  },
  {
    id: 'rapier', cls: 'sword', clsHe: 'חרב', name: 'רפייר',
    desc: 'להב דק וארוך של סייפים. מהירה מאוד, אבל נתקעת בחומר עבה.',
    length: 1.07, mass: 0.95, sharp: 0.45, control: 0.78, accent: '#B9C4D6',
  },
  {
    id: 'scimitar', cls: 'sword', clsHe: 'חרב', name: 'סימיטר',
    desc: 'סהר של פלדה מהמדבר. הקימור מושך את החיתוך ומעמיק אותו.',
    length: 0.85, mass: 1.0, sharp: 0.86, control: 0.63, accent: '#E0A030',
  },
  {
    id: 'jian', cls: 'sword', clsHe: 'חרב', name: 'ג׳יאן',
    desc: 'חרב סינית ישרה עם גדיל. קלה, מאוזנת ומתגמלת יד עדינה.',
    length: 0.83, mass: 0.8, sharp: 0.68, control: 0.82, accent: '#C4272F',
  },
  {
    id: 'dao', cls: 'sword', clsHe: 'חרב', name: 'דאו',
    desc: 'להב רחב שמתרחב לקראת הקצה. חובטת כמו גרזן וחותכת כמו חרב.',
    length: 0.75, mass: 1.45, sharp: 0.90, control: 0.60, accent: '#E04A1F',
  },
  {
    id: 'gladius', cls: 'sword', clsHe: 'חרב', name: 'גלדיוס',
    desc: 'חרב הלגיונרים. קצרה, רחבה ויציבה, טובה לתנועות קצרות.',
    length: 0.61, mass: 0.9, sharp: 0.74, control: 0.83, accent: '#9E2B25',
  },

  // Legendary (5)
  {
    id: 'brothers_a', cls: 'legendary', clsHe: 'אגדי', name: 'חרבות האחים: הבכור',
    desc: 'אח השמש. להב כהה עם חריץ בוער, נולד להילחם לצד אחיו.',
    length: 0.695, mass: 0.85, sharp: 0.88, control: 0.74, accent: '#FF5A1F',
  },
  {
    id: 'brothers_b', cls: 'legendary', clsHe: 'אגדי', name: 'חרבות האחים: הצעיר',
    desc: 'אח הירח. להב בהיר עם חריץ קר, קל ומדויק יותר מאחיו.',
    length: 0.695, mass: 0.70, sharp: 0.80, control: 0.85, accent: '#3FA9FF',
  },
  {
    id: 'autumn_flame', cls: 'legendary', clsHe: 'אגדי', name: 'להבת הסתיו',
    desc: 'להב גלי שליבתו גחלת. חד משני צדדיו, וסוחף את היד אחריו.',
    length: 0.90, mass: 1.4, sharp: 0.94, control: 0.56, accent: '#FF3B14',
  },
  {
    id: 'broken_mirror', cls: 'legendary', clsHe: 'אגדי', name: 'המראה השבורה',
    desc: 'שבעה רסיסים שרק קרן אור מחזיקה יחד. כמעט בלי משקל, וקשה מאוד לכוון אותה.',
    length: 0.86, mass: 0.4, sharp: 0.90, control: 0.42, accent: '#B57BFF',
  },
  {
    id: 'storm_horn', cls: 'legendary', clsHe: 'אגדי', name: 'קרן הסערה',
    desc: 'להב ענק עם גב משונן וברק כלוא בתוכו. מי שמצליח להניף אותו חותך הכול.',
    length: 1.03, mass: 2.4, sharp: 1.0, control: 0.50, accent: '#2FE0D0',
  },
];

export const TARGET_GROUPS = [
  { name: 'פירות', count: 11, matter: 'בשר פרי', detail: 'אבטיח, תפוז, תפוח, לימון, קיווי, רימון, אננס, קוקוס חלול, מלון, אפרסק ופיטאיה.' },
  { name: 'שטיחי טטאמי', count: 7, matter: 'קש דחוס', detail: 'יחיד, כפול ועבה, ועוד ארבעה שטיחים עם קו חיתוך אלכסוני מסומן מראש.' },
  { name: 'כוכבי שוריקן', count: 4, matter: 'פלדה', detail: 'מסתובבים במהירות באוויר: 4, 6 ו-8 קודקודים, וגם כוכב 5 להבים מעוקלים.' },
  { name: 'נייר ומטריות', count: 4, matter: 'נייר ומשי', detail: 'מגילה תלויה, קמע, ושתי מטריות נייר משומן בצבעי אדום ואינדיגו.' },
  { name: 'במבוק', count: 3, matter: 'עץ חלול', detail: 'במבוק ירוק, זהוב ושחור עם מחיצות פנימיות אטומות שנחתכות לכל האורך.' },
  { name: 'עצים', count: 3, matter: 'עץ מלא', detail: 'עצי אדר, אורן ודובדבן מלאים עם ענפים ועלים שנשמרים לפי קו החיתוך.' },
  { name: 'בקבוקי חלב', count: 3, matter: 'זכוכית', detail: 'חלב רגיל, תות וקפה בזכוכית שקופה עם תווית בעברית ונוזל שניתז בפגיעה.' },
  { name: 'נרות שעווה', count: 3, matter: 'שעווה', detail: 'נרות יפניים באדום, לבן ופרחוני עם פמוט מתכת ולהבת אנימה מצוירת.' },
  { name: 'פנסי נייר', count: 3, matter: 'נייר ומאור', detail: 'פנסים בצבעי אדום, לבן ואינדיגו עם גדיל תלוי ואור פנימי חם.' },
  { name: 'בקבוקי מים', count: 2, matter: 'פלסטיק', detail: 'בקבוק הירח ובקבוק הסערה עם תווית בעברית ופקק הברגה.' },
  { name: 'חבלים קלועים', count: 2, matter: 'חבל קש', detail: 'חבל עבה וחבל פסטיבל המתוחים על מסגרת עץ מאחור.' },
];
