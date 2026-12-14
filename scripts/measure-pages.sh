#!/bin/bash
# Measures median/p95 latency and transfer size of key pages. Run against `docker compose up` (optionally DEMO_STUDENTS=5000).
# usage: measure.sh label  -> prints median/p95 ms and transfer bytes per page
B=http://localhost:8080; cd "$(mktemp -d)"
tok=$(curl -s -c cj $B/Identity/Account/Login | grep -o 'name="__RequestVerificationToken" type="hidden" value="[^"]*' | sed 's/.*value="//')
curl -s -b cj -c cj -o /dev/null --data-urlencode "Input.Email=support@demo.local" --data-urlencode 'Input.Password=Demo!2026' --data-urlencode "__RequestVerificationToken=$tok" $B/Identity/Account/Login
for page in "/Students" "/Students?page=2" "/Students/Details/20" "/Reports" "/dashboard"; do
  for i in 1 2 3; do curl -s -b cj -o /dev/null -H "Accept-Encoding: br, gzip" $B$page; done
  times=(); for i in $(seq 1 40); do times+=($(curl -s -b cj -o /dev/null -H "Accept-Encoding: br, gzip" -w "%{time_total}" $B$page)); done
  bytes=$(curl -s -b cj -o /dev/null -H "Accept-Encoding: br, gzip" -w "%{size_download}" $B$page)
  printf "%s\n" "${times[@]}" | sort -n | awk -v p="$page" -v b="$bytes" '{a[NR]=$1} END {printf "%-24s median %6.1f ms  p95 %6.1f ms  %7d bytes\n", p, a[int(NR/2)]*1000, a[int(NR*0.95)]*1000, b}'
done
