Tier 2 Step 2 - Status Enums TODO:
- [x] Create Enums/StatusEnums.cs with all 8 enums + [JsonConverter] (all uppercase to match DB)
- [ ] Apply to UsrUser.Status entity + ValueConverter
- [ ] Apply to UserDto.Status + BootstrapStatusDto.Code
- [ ] Replace "ACTIVE"/"PENDING" string checks with enum values
- [ ] Repeat for other domains (one at a time)