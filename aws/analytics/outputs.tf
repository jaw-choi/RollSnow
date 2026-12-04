output "api_endpoint" {
  description = "Unity AnalyticsConfig.endpoint에 넣을 값"
  value       = "${aws_apigatewayv2_api.http.api_endpoint}/events"
}

output "client_api_key" {
  description = "Unity AnalyticsConfig.apiKey에 넣을 값 (terraform output -raw client_api_key)"
  value       = random_password.client_api_key.result
  sensitive   = true
}

output "bucket" {
  value = aws_s3_bucket.data.bucket
}

output "athena_workgroup" {
  value = aws_athena_workgroup.main.name
}
