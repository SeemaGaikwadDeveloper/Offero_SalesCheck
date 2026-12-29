-- Reference data: real, non-sample. Berlin is the only active city in the MVP.

INSERT INTO cities (id, name, slug, state, country_code, centroid, is_active)
VALUES ('0193f6a0-0000-7000-8000-000000000001', 'Berlin', 'berlin', 'Berlin', 'DE',
        ST_GeogFromText('SRID=4326;POINT(13.404954 52.520008)'), true);

INSERT INTO categories (id, slug, name_de, name_en, sort_order) VALUES
    ('0193f6a0-0000-7000-8000-000000000101', 'women',       'Damen',               'Women',                1),
    ('0193f6a0-0000-7000-8000-000000000102', 'men',         'Herren',              'Men',                  2),
    ('0193f6a0-0000-7000-8000-000000000103', 'kids',        'Kinder',              'Kids',                 3),
    ('0193f6a0-0000-7000-8000-000000000104', 'shoes',       'Schuhe',              'Shoes',                4),
    ('0193f6a0-0000-7000-8000-000000000105', 'accessories', 'Accessoires',         'Accessories',          5),
    ('0193f6a0-0000-7000-8000-000000000106', 'bags',        'Taschen',             'Bags',                 6),
    ('0193f6a0-0000-7000-8000-000000000107', 'sportswear',  'Sportbekleidung',     'Sportswear',           7),
    ('0193f6a0-0000-7000-8000-000000000108', 'outdoor',     'Outdoor',             'Outdoor',              8),
    ('0193f6a0-0000-7000-8000-000000000109', 'lingerie',    'Wäsche & Dessous',    'Lingerie & underwear', 9),
    ('0193f6a0-0000-7000-8000-000000000110', 'jewellery',   'Schmuck & Uhren',     'Jewellery & watches', 10);
