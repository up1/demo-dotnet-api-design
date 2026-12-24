# API :: Search Parcel
project=parcels

## System flow
1. User sends a search request of API `/api/parcels/search` with parcel number and cadastre map number.
   - User should provide list of fields to return in the search response.
2. System searches for parcels matching the provided criteria.
   - System validates the search request parameters.
   - If the parameters are invalid, the system returns an error response.
   - If the parameters are valid, the system proceeds to search for matching parcels.
     - Query data from database for parcels matching the search criteria.
3. System returns a list of matching parcels with their details.

## Input validation in table 

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| parcel_no | string | Yes | Parcel number to search for |
| cadastremap_no | string | Yes | Cadastre map number to search for |

## API Spec
- POST /api/parcels/search
```
{
    "page": 1,
    "pageSize": 20,
    "queryParams": {
        "parcel_no": "value1",
        "cadastremap_no": "value2"
    },
    "fields_to_return": ["cadastremapno", "ownername", "location", "parcel_info"]
}
```

- Response 200
```json
{
    "page": 1,
    "pageSize": 20,
    "searchCriteria": {
        "parcel_no": "value1",
        "cadastremap_no": "value2"
    },
    "items": [
        {
            "cadastremapno": "value",
            "ownername": "value",
            "location": {
                "lat": "value",
                "lng": "value"
            }, 
            "parcel_info": {
                "area": "value",
                "district": "value",
                "no": "value"
            }
        }
    ]
}
```

## Mapping response with database columns in table format
| Response Field | Database Column |
|----------------|----------------|
| cadastremapno | cadastremapno |
| ownername | owner_check |
| location.lat | geom (extract latitude with centroid) |
| location.lng | geom (extract longitude with centroid) |
| parcel_info.area | area |
| parcel_info.district | district |
| parcel_info.no | parcelno |

## Database

- Table: parcels
  - Columns:
    - parcelno (string)
    - cadastremapno (string)
    - road (string)
    - unit (string)
    - village (string)
    - district (string)
    - province (string)
    - purpose (string)
    - additionalstatements (string)
    - status (string)
    - area (string)
    - geom (string)
    - perimeter (string)
    - qualitystatus (string)
    - Description (string)
    - geoid (string)
    - villagecode (string)
    - isstate (string)
    - owner_check (string)
    - cadastremapno_old (string)
    - gid (string)
    - valid_from (string)
    - valid_till (string)
    - history (string)
    - urbanizationlevel (string)
    - landvaluezone_number (string)
    - roadtype (string)
    - updated (string)
    - app_type (string)
    - parcelno_old (string)
    - placeholder_geometry (string)
    - survey_source (string)
    - road_reserve (string)
    - address_id (string)
    - stateland_aquisition (string)
