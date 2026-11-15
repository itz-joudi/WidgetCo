using 'main.bicep'

// Fill in your own values (not secrets: an object id and a login name). Get them with:
//   az ad signed-in-user show --query "{id:id, upn:userPrincipalName}"
//   curl https://api.ipify.org
param location = 'italynorth' // App Service quota is 0 in germanywestcentral + polandcentral on Azure for Students
param adminObjectId = readEnvironmentVariable('WIDGETCO_ADMIN_OBJECT_ID', '')
param adminLogin = readEnvironmentVariable('WIDGETCO_ADMIN_LOGIN', '')
param clientIpAddress = readEnvironmentVariable('WIDGETCO_CLIENT_IP', '')
