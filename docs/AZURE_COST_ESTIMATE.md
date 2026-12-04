# Azure cost estimate

**Actual Phase 5B charges: USD 0.** No Azure resources were created. The following is a future, low-traffic 30-day planning estimate in USD for Azure Public Cloud with East US 2 as an example. Check the current Azure calculator for the actual region, offer, currency and usage before enabling deployment.

| Meter | Planning assumption | Approximate monthly amount |
|---|---|---:|
| Container Apps Consumption | Two apps at 0.25 vCPU and 0.5 GiB, scale to zero, sparse traffic and occasional one-off jobs. Shared grants cover the example if available. Additional active replica time, requests and jobs can be billed. | $0 within shared grants |
| Azure SQL Basic | One 5 DTU database with 2 GB included, provisioned throughout the month. | About $5 |
| ACR Basic | One registry at a budgeting assumption of roughly $0.17/day, with storage below the included 10 GB. | About $5 |
| Private Link and private DNS | One SQL private endpoint at a budgeting assumption of $0.01/hour × 730 hours, one zone at about $0.50, small traffic below the reserve. | About $8 before data processing |
| Logs, storage and network | No Log Analytics workspace, no persistent application volumes, modest SQL data/backup footprint and infrequent image pulls. Egress, DNS queries, image storage overage, backup retention changes and optional telemetry can add charges. | Variable |

Allow **about $18/month in baseline infrastructure**, and budget **$20–30/month** for a small demo before tax and any elevated usage. The ACR and endpoint assumptions are planning inputs, since the public price tables require regional selection to show those rate values. The [Azure pricing calculator](https://azure.microsoft.com/en-us/pricing/calculator/) is the source for a subscription-specific estimate. [SQL pricing](https://azure.microsoft.com/en-us/pricing/details/azure-sql-database/single/) · [ACR pricing](https://azure.microsoft.com/en-us/pricing/details/container-registry/) · [Private Link pricing](https://azure.microsoft.com/en-us/pricing/details/private-link/) · [DNS pricing](https://azure.microsoft.com/en-us/pricing/details/dns/)

Container Apps Consumption advertises a monthly grant of 180,000 vCPU-seconds, 360,000 GiB-seconds and two million requests per subscription. Other apps can use the grant. Setting a nonzero minimum reduces cold starts and can increase idle charges. Azure SQL offers a separate free serverless configuration for eligible subscriptions, with 100,000 vCore-seconds and 32 GB each of data and backups for qualifying databases. The configured Basic DTU database does not assume that offer. ACR can incur charges while apps are idle. [Container Apps pricing](https://azure.microsoft.com/en-us/pricing/details/container-apps/) · [Azure SQL free offer](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer)

Set an Azure budget and review usage by resource group when authorized. Budget alerts are notifications that can lag and do not pause resources or guarantee a spending cap. Use narrow scope, low replica limits and operator review of unused resources. [Azure Cost Management budgets](https://learn.microsoft.com/en-us/azure/cost-management/tutorial-acm-create-budgets)
