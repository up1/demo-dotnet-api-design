-- Sample data for local runs only. geom is WKT in WGS84 (longitude latitude).
INSERT INTO parcels (gid, parcelno, cadastremapno, owner_check, geom, area, district) VALUES
    ('1', '1001', '5136-I-1234', 'Sample Owner A',
     'POLYGON((100.5000 13.7500, 100.5010 13.7500, 100.5010 13.7510, 100.5000 13.7510, 100.5000 13.7500))',
     '1-0-0', 'Phra Nakhon'),
    ('2', '1002', '5136-I-1234', 'Sample Owner B',
     'POLYGON((100.5020 13.7500, 100.5030 13.7500, 100.5030 13.7510, 100.5020 13.7510, 100.5020 13.7500))',
     '0-2-50', 'Phra Nakhon')
ON CONFLICT (gid) DO NOTHING;
