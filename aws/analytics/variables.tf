variable "region" {
  description = "AWS 리전 (서울)"
  type        = string
  default     = "ap-northeast-2"
}

variable "raw_retention_days" {
  description = "원본 이벤트 보관 기간(일). 개인정보 처리방침과 맞춘다."
  type        = number
  default     = 365
}

variable "throttle_rate" {
  description = "API 초당 평균 요청 한도"
  type        = number
  default     = 50
}

variable "throttle_burst" {
  description = "API 순간 최대 요청 수"
  type        = number
  default     = 100
}
